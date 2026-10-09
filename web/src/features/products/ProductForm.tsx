import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Group, SimpleGrid, Stack, TextInput } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { applyServerErrors } from '../../api/forms';
import { FormError } from '../../components/FormError';
import { optionalText, orNull, requiredText } from '../../components/validation';
import type { CreateProductRequest, Product } from './api';

const schema = z.object({
  // Same rule as the API: letters, digits, '.', '-', '_'; must start with a letter or digit.
  sku: requiredText('SKU', 50).regex(/^[A-Za-z0-9][A-Za-z0-9._-]*$/, "SKU may contain letters, digits, '.', '-' and '_' only."),
  name: requiredText('Product name', 150),
  brand: optionalText('Brand', 100),
  category: optionalText('Category', 100),
});
type FormValues = z.infer<typeof schema>;
const fields = ['sku', 'name', 'brand', 'category'] as const;

/** On edit the SKU is shown read-only and never sent: past reports refer to it. */
export function ProductForm({ product, onSubmit, onCancel }: {
  product?: Product;
  onSubmit: (body: CreateProductRequest) => Promise<unknown>;
  onCancel: () => void;
}) {
  const [serverError, setServerError] = useState<unknown>(null);
  const [fieldErrorsShown, setFieldErrorsShown] = useState(false);

  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      sku: product?.sku ?? '', name: product?.name ?? '', brand: product?.brand ?? '', category: product?.category ?? '',
    },
  });

  const submit = handleSubmit(async (v) => {
    setServerError(null);
    try {
      await onSubmit({ sku: v.sku.trim(), name: v.name.trim(), brand: orNull(v.brand), category: orNull(v.category) });
    } catch (error) {
      setFieldErrorsShown(applyServerErrors(error, setError, fields));
      setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <FormError error={serverError} fieldErrorsShown={fieldErrorsShown} />
        <TextInput
          label="SKU"
          withAsterisk={!product}
          readOnly={!!product} // not "disabled": React Hook Form drops disabled values
          variant={product ? 'filled' : 'default'}
          description={product ? 'The SKU cannot be changed after creation.' : 'Stored in upper case.'}
          error={errors.sku?.message}
          data-autofocus={!product || undefined}
          {...register('sku')}
        />
        <TextInput label="Product name" withAsterisk error={errors.name?.message} data-autofocus={!!product || undefined} {...register('name')} />
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <TextInput label="Brand" error={errors.brand?.message} {...register('brand')} />
          <TextInput label="Category" error={errors.category?.message} {...register('category')} />
        </SimpleGrid>
        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onCancel}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>{product ? 'Save changes' : 'Create product'}</Button>
        </Group>
      </Stack>
    </form>
  );
}
