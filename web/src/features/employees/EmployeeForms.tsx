import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Group, PasswordInput, SimpleGrid, Stack, Text, TextInput } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { ApiError } from '../../api/client';
import { applyServerErrors } from '../../api/forms';
import { FormError } from '../../components/FormError';
import { newPassword, optionalPhone, orNull, requiredText } from '../../components/validation';
import type { CreateEmployeeRequest, Employee } from './api';

const email = z.string().trim().min(1, 'Email is required.').max(256).pipe(z.email('Enter a valid email address.'));

const createSchema = z.object({
  fullName: requiredText('Full name', 150),
  email,
  phoneNumber: optionalPhone,
  password: newPassword,
});
const editSchema = createSchema.omit({ password: true });

type CreateValues = z.infer<typeof createSchema>;
const fields = ['fullName', 'email', 'phoneNumber', 'password'] as const;

/**
 * Create: name, email (= login), phone, initial password.
 * Edit: the same without password (passwords are changed with "Reset password").
 */
export function EmployeeForm({ employee, onSubmit, onCancel }: {
  employee?: Employee;
  onSubmit: (body: CreateEmployeeRequest) => Promise<unknown>;
  onCancel: () => void;
}) {
  const [serverError, setServerError] = useState<unknown>(null);
  const [fieldErrorsShown, setFieldErrorsShown] = useState(false);

  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<CreateValues>({
    // On edit the password field doesn't exist; validate without it.
    resolver: zodResolver((employee ? editSchema : createSchema) as typeof createSchema),
    defaultValues: {
      fullName: employee?.fullName ?? '', email: employee?.email ?? '', phoneNumber: employee?.phoneNumber ?? '', password: '',
    },
  });

  const submit = handleSubmit(async (v) => {
    setServerError(null);
    try {
      await onSubmit({ fullName: v.fullName.trim(), email: v.email.trim(), phoneNumber: orNull(v.phoneNumber), password: v.password });
    } catch (error) {
      setFieldErrorsShown(applyServerErrors(error, setError, fields));
      setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <FormError error={serverError} fieldErrorsShown={fieldErrorsShown} />
        <TextInput label="Full name" withAsterisk data-autofocus error={errors.fullName?.message} {...register('fullName')} />
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <TextInput label="Email" type="email" withAsterisk description="Used to sign in." autoComplete="off"
            error={errors.email?.message} {...register('email')} />
          <TextInput label="Phone" type="tel" placeholder="+966 55 123 4567" error={errors.phoneNumber?.message} {...register('phoneNumber')} />
        </SimpleGrid>
        {!employee && (
          <PasswordInput label="Initial password" withAsterisk autoComplete="new-password"
            description="At least 8 characters with an uppercase letter, a lowercase letter and a digit. Share it with the employee securely."
            error={errors.password?.message} {...register('password')} />
        )}
        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onCancel}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>{employee ? 'Save changes' : 'Register employee'}</Button>
        </Group>
      </Stack>
    </form>
  );
}

const resetSchema = z.object({ newPassword }).required();
type ResetValues = z.infer<typeof resetSchema>;

export function ResetPasswordForm({ employee, onSubmit, onCancel }: {
  employee: Employee;
  onSubmit: (newPassword: string) => Promise<unknown>;
  onCancel: () => void;
}) {
  const [serverError, setServerError] = useState<unknown>(null);
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<ResetValues>({
    resolver: zodResolver(resetSchema),
    defaultValues: { newPassword: '' },
  });

  const submit = handleSubmit(async (v) => {
    setServerError(null);
    try {
      await onSubmit(v.newPassword);
    } catch (error) {
      // The API reports password-policy failures on its "Password" field.
      const messages = error instanceof ApiError ? error.fieldErrors.Password : undefined;
      if (messages?.length) setError('newPassword', { type: 'server', message: messages.join(' ') });
      else setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <Text size="sm">
          Sets a new password for <b>{employee.fullName}</b>. It also unlocks the account and signs them out of any open sessions.
        </Text>
        <FormError error={serverError} fieldErrorsShown={false} />
        <PasswordInput label="New password" withAsterisk data-autofocus autoComplete="new-password"
          error={errors.newPassword?.message} {...register('newPassword')} />
        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onCancel}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>Set password</Button>
        </Group>
      </Stack>
    </form>
  );
}
