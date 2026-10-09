import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Group, SimpleGrid, Stack, TextInput } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { applyServerErrors } from '../../api/forms';
import { FormError } from '../../components/FormError';
import { optionalPhone, optionalText, orNull, requiredText } from '../../components/validation';
import type { SaveStoreRequest, Store } from './api';

const schema = z.object({
  name: requiredText('Store name', 150),
  address: requiredText('Address', 300),
  city: requiredText('City', 100),
  contactName: optionalText('Contact name', 100),
  contactPhone: optionalPhone,
});
type FormValues = z.infer<typeof schema>;
const fields = ['name', 'address', 'city', 'contactName', 'contactPhone'] as const;

export function StoreForm({ store, onSubmit, onCancel }: {
  store?: Store;
  onSubmit: (body: SaveStoreRequest) => Promise<unknown>;
  onCancel: () => void;
}) {
  const [serverError, setServerError] = useState<unknown>(null);
  const [fieldErrorsShown, setFieldErrorsShown] = useState(false);

  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      name: store?.name ?? '',
      address: store?.address ?? '',
      city: store?.city ?? '',
      contactName: store?.contactName ?? '',
      contactPhone: store?.contactPhone ?? '',
    },
  });

  const submit = handleSubmit(async (v) => {
    setServerError(null);
    try {
      await onSubmit({
        name: v.name.trim(), address: v.address.trim(), city: v.city.trim(),
        contactName: orNull(v.contactName), contactPhone: orNull(v.contactPhone),
      });
    } catch (error) {
      setFieldErrorsShown(applyServerErrors(error, setError, fields));
      setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <FormError error={serverError} fieldErrorsShown={fieldErrorsShown} />
        <TextInput label="Store name" withAsterisk data-autofocus error={errors.name?.message} {...register('name')} />
        <TextInput label="Address" withAsterisk error={errors.address?.message} {...register('address')} />
        <TextInput label="City" withAsterisk error={errors.city?.message} {...register('city')} />
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <TextInput label="Contact name" error={errors.contactName?.message} {...register('contactName')} />
          <TextInput label="Contact phone" type="tel" placeholder="+966 11 000 0000" error={errors.contactPhone?.message} {...register('contactPhone')} />
        </SimpleGrid>
        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onCancel}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>{store ? 'Save changes' : 'Create store'}</Button>
        </Group>
      </Stack>
    </form>
  );
}
