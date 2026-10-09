import { Button, Center, Stack, Text, Title } from '@mantine/core';
import { Link } from 'react-router';

export function NotFoundPage() {
  return (
    <Center py="xl">
      <Stack align="center" gap="xs">
        <Title order={1} size="h3">Page not found</Title>
        <Text c="dimmed">The page you opened does not exist.</Text>
        <Button component={Link} to="/" variant="light">Go to my home page</Button>
      </Stack>
    </Center>
  );
}
