import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Group, SimpleGrid, Stack, TextInput } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { applyServerErrors } from '../../api/forms';
import { FormError } from '../../components/FormError';
import { orNull } from '../../components/validation';
import type { CreateProductRequest, Product } from './api';
import { ProductImageField } from './ProductImageField';
import { productSchema as schema, type ImageChange } from './rules';

type FormValues = z.infer<typeof schema>;
const fields = ['sku', 'name', 'brand', 'category'] as const;

/**
 * On edit the SKU is shown read-only and never sent: past reports refer to it.
 * The image is saved after the product itself (it needs the product's id).
 */
export function ProductForm({ product, onSubmit, onCancel }: {
  product?: Product;
  onSubmit: (body: CreateProductRequest, image: ImageChange) => Promise<unknown>;
  onCancel: () => void;
}) {
  const [serverError, setServerError] = useState<unknown>(null);
  const [fieldErrorsShown, setFieldErrorsShown] = useState(false);
  const [image, setImage] = useState<ImageChange>({ kind: 'keep' });

  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      sku: product?.sku ?? '', name: product?.name ?? '', brand: product?.brand ?? '', category: product?.category ?? '',
    },
  });

  const submit = handleSubmit(async (v) => {
    setServerError(null);
    try {
      await onSubmit({ sku: v.sku.trim(), name: v.name.trim(), brand: orNull(v.brand), category: orNull(v.category) }, image);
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
        <ProductImageField currentUrl={product?.imageUrl ?? null} value={image} onChange={setImage} />
        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onCancel}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>{product ? 'Save changes' : 'Create product'}</Button>
        </Group>
      </Stack>
    </form>
  );
}
