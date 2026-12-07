import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Box, Button, Center, Divider, Paper, PasswordInput, Stack, Text, TextInput, Title } from '@mantine/core';
import { IconAlertCircle } from '@tabler/icons-react';
import { useForm } from 'react-hook-form';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { z } from 'zod';
import { ApiError } from '../../api/client';
import type { Role } from '../../api/types';
import { homePathFor, useCurrentUser, useDemoInfo, useDemoSignIn, useLogin } from './api';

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
  const demoInfo = useDemoInfo();
  const demoSignIn = useDemoSignIn();

  const { register, handleSubmit, formState: { errors } } = useForm<LoginForm>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  const returnTo = (location.state as { from?: string } | null)?.from;

  // Already signed in (e.g. pressed Back after logging in): go home.
  if (currentUser && !login.isPending && !demoSignIn.isPending) return <Navigate to={returnTo ?? homePathFor(currentUser.role)} replace />;

  const onSubmit = handleSubmit((values) =>
    login.mutate(values, {
      onSuccess: (user) => navigate(returnTo ?? homePathFor(user.role), { replace: true }),
    }),
  );

  const tryAs = (role: Role) =>
    demoSignIn.mutate(role, {
      onSuccess: (user) => navigate(returnTo ?? homePathFor(user.role), { replace: true }),
    });

  const failure = login.error instanceof ApiError ? login.error : null;
  const demoFailure = demoSignIn.error instanceof ApiError ? demoSignIn.error : null;
  const busy = login.isPending || demoSignIn.isPending;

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
            <Button type="submit" loading={login.isPending} disabled={demoSignIn.isPending} fullWidth>
              Sign in
            </Button>
          </Stack>
        </form>

        {/* Only on a showcase deployment (Demo:Enabled). The server decides; this just asks. */}
        {demoInfo.data?.enabled && (
          <Stack gap="xs" mt="lg">
            <Divider label="No account? Try the demo" labelPosition="center" />
            {demoSignIn.error && (
              <Alert color="red" icon={<IconAlertCircle size={18} />} title={demoFailure?.title ?? 'The demo is not available.'} role="alert">
                {demoFailure ? demoFailure.problem.detail : 'Please try again.'}
              </Alert>
            )}
            <Button variant="light" fullWidth disabled={busy && demoSignIn.variables !== 'Manager'}
              loading={demoSignIn.isPending && demoSignIn.variables === 'Manager'} onClick={() => tryAs('Manager')}>
              Try as Manager
            </Button>
            <Button variant="light" fullWidth disabled={busy && demoSignIn.variables !== 'Employee'}
              loading={demoSignIn.isPending && demoSignIn.variables === 'Employee'} onClick={() => tryAs('Employee')}>
              Try as Field employee
            </Button>
            <Text size="xs" c="dimmed" ta="center">
              No password needed. Everyone shares the same sample data, which is reset every day.
            </Text>
          </Stack>
        )}
      </Paper>
    </Center>
  );
}
