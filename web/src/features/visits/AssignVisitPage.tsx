import { zodResolver } from '@hookform/resolvers/zod';
import { Anchor, Breadcrumbs, Button, Card, Group, SimpleGrid, Stack, Text, TextInput, Textarea } from '@mantine/core';
import dayjs from 'dayjs';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { z } from 'zod';
import { applyServerErrors } from '../../api/forms';
import { FormError } from '../../components/FormError';
import { PageHeader } from '../../components/PageHeader';
import { RemoteMultiSelect, RemoteSelect } from '../../components/RemoteSelect';
import { notifySuccess } from '../../components/feedback';
import { activeProductOptions, employeeOptions, storeOptions } from '../../components/optionSources';
import { useCreateVisit } from './api';

// Only ACTIVE stores, employees and products can be assigned (BR-1); the server checks again.
const activeStores = storeOptions(true);
const activeEmployees = employeeOptions(true);

const schema = z.object({
  storeId: z.string().min(1, 'Choose a store.'),
  employeeId: z.string().min(1, 'Choose a field employee.'),
  plannedDate: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'Choose a date.'),
  instructions: z.string().max(2000, 'At most 2000 characters.'),
  productIds: z.array(z.string()).min(1, 'Choose at least one product to check.').max(100, 'At most 100 products.'),
});
type FormValues = z.infer<typeof schema>;
const fields = ['storeId', 'employeeId', 'plannedDate', 'instructions', 'productIds'] as const;

/**
 * Plan one visit: who goes where, on which day, to check which products.
 * ?storeId= / ?employeeId= pre-fill the form (e.g. from an employee's page).
 */
export function AssignVisitPage() {
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const create = useCreateVisit();
  const [serverError, setServerError] = useState<unknown>(null);
  const [fieldErrorsShown, setFieldErrorsShown] = useState(false);

  // The browser's today is only a hint for the date picker; the server decides "today" in Riyadh time.
  const today = dayjs().format('YYYY-MM-DD');

  const { register, control, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      storeId: params.get('storeId') ?? '',
      employeeId: params.get('employeeId') ?? '',
      plannedDate: today,
      instructions: '',
      productIds: [],
    },
  });

  const submit = handleSubmit(async (v) => {
    setServerError(null);
    try {
      const visit = await create.mutateAsync({
        storeId: Number(v.storeId),
        employeeId: v.employeeId,
        plannedDate: v.plannedDate,
        instructions: v.instructions.trim() || null,
        productIds: v.productIds.map(Number),
      });
      notifySuccess(`Visit assigned to ${visit.employee.fullName} at ${visit.store.name}.`);
      navigate(`/visits/${visit.id}`);
    } catch (error) {
      setFieldErrorsShown(applyServerErrors(error, setError, fields));
      setServerError(error);
    }
  });

  return (
    <>
      <Breadcrumbs mb="sm">
        <Anchor component={Link} to="/visits" size="sm">Visits</Anchor>
        <Text size="sm">Assign</Text>
      </Breadcrumbs>
      <PageHeader title="Assign visit" description="One field employee, one store, one day, and the products to check." />

      <Card withBorder maw={760} p="lg">
        <form onSubmit={submit} noValidate>
          <Stack>
            <FormError error={serverError} fieldErrorsShown={fieldErrorsShown} />
            <SimpleGrid cols={{ base: 1, sm: 2 }}>
              <Controller control={control} name="storeId" render={({ field }) => (
                <RemoteSelect source={activeStores} label="Store" placeholder="Search active stores" withAsterisk
                  value={field.value || null} onChange={(v) => field.onChange(v ?? '')} error={errors.storeId?.message} />
              )} />
              <Controller control={control} name="employeeId" render={({ field }) => (
                <RemoteSelect source={activeEmployees} label="Field employee" placeholder="Search active employees" withAsterisk
                  value={field.value || null} onChange={(v) => field.onChange(v ?? '')} error={errors.employeeId?.message} />
              )} />
            </SimpleGrid>
            <TextInput type="date" label="Planned date" withAsterisk min={today} w={{ base: '100%', sm: 220 }}
              description="Today or later." error={errors.plannedDate?.message} {...register('plannedDate')} />
            <Controller control={control} name="productIds" render={({ field }) => (
              <RemoteMultiSelect source={activeProductOptions} label="Products to check" placeholder="Search by name or SKU" withAsterisk
                value={field.value} onChange={field.onChange} error={errors.productIds?.message} />
            )} />
            <Textarea label="Instructions" placeholder="e.g. Check the beverage aisle and the snack end-cap." autosize minRows={3}
              error={errors.instructions?.message} {...register('instructions')} />
            <Group justify="flex-end">
              <Button variant="default" component={Link} to="/visits">Cancel</Button>
              <Button type="submit" loading={isSubmitting}>Assign visit</Button>
            </Group>
          </Stack>
        </form>
      </Card>
    </>
  );
}
