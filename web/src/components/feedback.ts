import { notifications } from '@mantine/notifications';
import { ApiError } from '../api/client';

export function notifySuccess(message: string) {
  notifications.show({ color: 'teal', message, autoClose: 3000 });
}

export function notifyWarning(title: string, message: string) {
  notifications.show({ color: 'yellow', title, message, autoClose: 10000 });
}

/** For actions outside a form (activate, deactivate…): show the server's own explanation. */
export function notifyError(error: unknown) {
  const apiError = error instanceof ApiError ? error : null;
  notifications.show({
    color: 'red',
    title: apiError?.title ?? 'Something went wrong.',
    message: apiError?.problem.detail ?? 'Please try again.',
    autoClose: 8000,
  });
}
