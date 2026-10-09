import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Group, Stack, Text, TextInput, Textarea } from '@mantine/core';
import dayjs from 'dayjs';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import { applyServerErrors } from '../../api/forms';
import { FormError } from '../../components/FormError';
import { RemoteSelect } from '../../components/RemoteSelect';
import { notifySuccess } from '../../components/feedback';
import { employeeOptions } from '../../components/optionSources';
import { useCancelVisit, useReassignVisit, useRescheduleVisit } from './api';
import type { VisitDetails } from './types';

/**
 * Manager actions on one visit. Which buttons appear follows the visit's status, but the server
 * enforces the same rules: if the employee starts the visit meanwhile, the server answers 409 and
 * the form shows why.
 */

function useFormSubmit() {
  const [serverError, setServerError] = useState<unknown>(null);
  const [fieldErrorsShown, setFieldErrorsShown] = useState(false);
  return { serverError, setServerError, fieldErrorsShown, setFieldErrorsShown };
}

const rescheduleSchema = z.object({ plannedDate: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'Choose a date.') });

export function RescheduleForm({ visit, onDone, onCancel }: { visit: VisitDetails; onDone: () => void; onCancel: () => void }) {
  const reschedule = useRescheduleVisit();
  const state = useFormSubmit();
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(rescheduleSchema),
    defaultValues: { plannedDate: visit.plannedDate },
  });

  const submit = handleSubmit(async ({ plannedDate }) => {
    state.setServerError(null);
    try {
      await reschedule.mutateAsync({ id: visit.id, plannedDate });
      notifySuccess('Visit rescheduled.');
      onDone();
    } catch (error) {
      state.setFieldErrorsShown(applyServerErrors(error, setError, ['plannedDate']));
      state.setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <FormError error={state.serverError} fieldErrorsShown={state.fieldErrorsShown} />
        <TextInput type="date" label="New planned date" withAsterisk data-autofocus min={dayjs().format('YYYY-MM-DD')}
          error={errors.plannedDate?.message} {...register('plannedDate')} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onCancel}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>Reschedule</Button>
        </Group>
      </Stack>
    </form>
  );
}

const activeEmployees = employeeOptions(true);
const reassignSchema = z.object({ employeeId: z.string().min(1, 'Choose a field employee.') });

export function ReassignForm({ visit, onDone, onCancel }: { visit: VisitDetails; onDone: () => void; onCancel: () => void }) {
  const reassign = useReassignVisit();
  const state = useFormSubmit();
  const { control, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(reassignSchema),
    defaultValues: { employeeId: '' },
  });

  const submit = handleSubmit(async ({ employeeId }) => {
    state.setServerError(null);
    try {
      const updated = await reassign.mutateAsync({ id: visit.id, employeeId });
      notifySuccess(`Visit reassigned to ${updated.employee.fullName}.`);
      onDone();
    } catch (error) {
      state.setFieldErrorsShown(applyServerErrors(error, setError, ['employeeId']));
      state.setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <Text size="sm">Currently assigned to <b>{visit.employee.fullName}</b>.</Text>
        <FormError error={state.serverError} fieldErrorsShown={state.fieldErrorsShown} />
        <Controller control={control} name="employeeId" render={({ field }) => (
          <RemoteSelect source={activeEmployees} label="New field employee" withAsterisk placeholder="Search active employees"
            value={field.value || null} onChange={(v) => field.onChange(v ?? '')} error={errors.employeeId?.message} />
        )} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onCancel}>Cancel</Button>
          <Button type="submit" loading={isSubmitting}>Reassign</Button>
        </Group>
      </Stack>
    </form>
  );
}

const cancelSchema = z.object({ reason: z.string().trim().min(1, 'A reason is required.').max(500, 'At most 500 characters.') });

export function CancelVisitForm({ visit, onDone, onCancel }: { visit: VisitDetails; onDone: () => void; onCancel: () => void }) {
  const cancel = useCancelVisit();
  const state = useFormSubmit();
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm({
    resolver: zodResolver(cancelSchema),
    defaultValues: { reason: '' },
  });

  const submit = handleSubmit(async ({ reason }) => {
    state.setServerError(null);
    try {
      await cancel.mutateAsync({ id: visit.id, reason: reason.trim() });
      notifySuccess('Visit cancelled.');
      onDone();
    } catch (error) {
      state.setFieldErrorsShown(applyServerErrors(error, setError, ['reason']));
      state.setServerError(error);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <Stack>
        <Text size="sm">
          The visit is kept in the history as Cancelled{visit.status === 'InProgress' && ', including anything recorded so far'}.
          This cannot be undone.
        </Text>
        <FormError error={state.serverError} fieldErrorsShown={state.fieldErrorsShown} />
        <Textarea label="Reason" withAsterisk data-autofocus autosize minRows={2} placeholder="e.g. Store closed for inventory"
          error={errors.reason?.message} {...register('reason')} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onCancel}>Keep visit</Button>
          <Button type="submit" color="red" loading={isSubmitting}>Cancel visit</Button>
        </Group>
      </Stack>
    </form>
  );
}
