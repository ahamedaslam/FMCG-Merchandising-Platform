import { zodResolver } from '@hookform/resolvers/zod';
import { ActionIcon, Button, Card, Group, Select, Stack, Text, Textarea, Title } from '@mantine/core';
import { modals } from '@mantine/modals';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import { FormError } from '../../components/FormError';
import { notifyError } from '../../components/feedback';
import { FormModal } from '../../components/listing';
import { issueCategoryLabels, type IssueCategory, type VisitDetails } from '../visits/types';
import { useAddIssue, useRemoveIssue } from './api';

const categories = Object.entries(issueCategoryLabels).map(([value, label]) => ({ value, label }));

const schema = z.object({
  category: z.string().min(1, 'Choose a category.'),
  productId: z.string(),
  description: z.string().trim().min(1, 'Describe the issue.').max(1000, 'At most 1000 characters.'),
});

export function IssuesEditor({ visit }: { visit: VisitDetails }) {
  const [adding, setAdding] = useState(false);
  const remove = useRemoveIssue(visit.id);

  const confirmRemove = (issueId: number, label: string) => modals.openConfirmModal({
    title: 'Remove this issue?',
    children: <Text size="sm">{label}</Text>,
    labels: { confirm: 'Remove', cancel: 'Keep' },
    confirmProps: { color: 'red' },
    onConfirm: () => remove.mutate(issueId, { onError: notifyError }),
  });

  return (
    <Card withBorder padding="md" component="section" aria-label="Merchandising issues">
      <Group justify="space-between" mb="sm">
        <Title order={2} size="h5">Merchandising issues</Title>
        <Button size="xs" variant="light" leftSection={<IconPlus size={14} />} onClick={() => setAdding(true)}>Add issue</Button>
      </Group>
      {visit.issues.length === 0 ? (
        <Text size="sm" c="dimmed">None reported. Add one for problems like wrong shelf placement, pricing or damaged stock.</Text>
      ) : (
        <Stack gap="xs">
          {visit.issues.map((i) => (
            <Group key={i.id} justify="space-between" wrap="nowrap" align="flex-start">
              <div style={{ minWidth: 0 }}>
                <Text size="sm" fw={500}>{issueCategoryLabels[i.category]}{i.productName && ` · ${i.productName}`}</Text>
                <Text size="sm">{i.description}</Text>
              </div>
              <ActionIcon variant="subtle" color="red" aria-label={`Remove issue: ${i.description}`}
                onClick={() => confirmRemove(i.id, i.description)}>
                <IconTrash size={16} />
              </ActionIcon>
            </Group>
          ))}
        </Stack>
      )}
      <FormModal opened={adding} onClose={() => setAdding(false)} title="Add merchandising issue">
        {adding && <IssueForm visit={visit} onDone={() => setAdding(false)} />}
      </FormModal>
    </Card>
  );
}

function IssueForm({ visit, onDone }: { visit: VisitDetails; onDone: () => void }) {
  const add = useAddIssue(visit.id);
  const [serverError, setServerError] = useState<unknown>(null);
  const { register, control, handleSubmit, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(schema),
    defaultValues: { category: '', productId: '', description: '' },
  });

  const submit = handleSubmit(async (v) => {
    setServerError(null);
    try {
      await add.mutateAsync({
        category: v.category as IssueCategory,
        productId: v.productId ? Number(v.productId) : null,
        description: v.description.trim(),
      });
      onDone();
    } catch (error) {
      setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <FormError error={serverError} fieldErrorsShown={false} />
        <Controller control={control} name="category" render={({ field }) => (
          <Select label="Category" withAsterisk data={categories} value={field.value || null}
            onChange={(v) => field.onChange(v ?? '')} error={errors.category?.message} allowDeselect={false} />
        )} />
        <Controller control={control} name="productId" render={({ field }) => (
          <Select label="Product (optional)" clearable placeholder="Whole store / not product-specific"
            data={visit.productChecks.map((c) => ({ value: String(c.productId), label: c.productName }))}
            value={field.value || null} onChange={(v) => field.onChange(v ?? '')} />
        )} />
        <Textarea label="What did you find?" withAsterisk autosize minRows={3} error={errors.description?.message} {...register('description')} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onDone}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>Add issue</Button>
        </Group>
      </Stack>
    </form>
  );
}
