import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Box, Button, Center, Paper, PasswordInput, Stack, Text, TextInput, Title } from '@mantine/core';
import { IconAlertCircle } from '@tabler/icons-react';
import { useForm } from 'react-hook-form';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { z } from 'zod';
import { ApiError } from '../../api/client';
import { homePathFor, useCurrentUser, useLogin } from './api';

/**
 * Frontend checks only spare the user a round trip; the server re-validates everything and is the
 * authority (e.g. it alone knows whether the account is locked).
 */
const loginSchema = z.object({
  email: z.string().trim().min(1, 'Enter your email.').pipe(z.email('Enter a valid email address.')),
  password: z.string().min(1, 'Enter your password.'),
});

type LoginForm = z.infer<typeof loginSchema>;

export function LoginPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const { data: currentUser } = useCurrentUser();
  const login = useLogin();

  const { register, handleSubmit, formState: { errors } } = useForm<LoginForm>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  const returnTo = (location.state as { from?: string } | null)?.from;

  // Already signed in (e.g. pressed Back after logging in): go home.
  if (currentUser && !login.isPending) return <Navigate to={returnTo ?? homePathFor(currentUser.role)} replace />;

  const onSubmit = handleSubmit((values) =>
    login.mutate(values, {
      onSuccess: (user) => navigate(returnTo ?? homePathFor(user.role), { replace: true }),
    }),
  );

  const failure = login.error instanceof ApiError ? login.error : null;

  return (
    <Center mih="100dvh" p="md" bg="var(--mantine-color-gray-0)">
      <Paper withBorder shadow="sm" radius="md" p="xl" w="100%" maw={400}>
        <form onSubmit={onSubmit} noValidate>
          <Stack>
            <Box>
              <Title order={1} size="h2">FieldOps</Title>
              <Text c="dimmed" size="sm">Field execution &amp; merchandising</Text>
            </Box>

            {login.error && (
              <Alert color="red" icon={<IconAlertCircle size={18} />} title={failure?.title ?? 'Sign-in failed.'} role="alert">
                {failure ? failure.problem.detail : 'Please try again.'}
              </Alert>
            )}

            <TextInput
              label="Email"
              type="email"
              autoComplete="username"
              autoFocus
              error={errors.email?.message}
              {...register('email')}
            />
            <PasswordInput
              label="Password"
              autoComplete="current-password"
              error={errors.password?.message}
              {...register('password')}
            />
            <Button type="submit" loading={login.isPending} fullWidth>
              Sign in
            </Button>
          </Stack>
        </form>
      </Paper>
    </Center>
  );
}
