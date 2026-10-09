import { ActionIcon, Menu, Text } from '@mantine/core';
import { modals } from '@mantine/modals';
import { IconDots, IconKey, IconPencil, IconPlayerPause, IconPlayerPlay } from '@tabler/icons-react';
import { useState } from 'react';
import { notifyError, notifySuccess, notifyWarning } from '../../components/feedback';
import { FormModal } from '../../components/listing';
import { EmployeeForm, ResetPasswordForm } from './EmployeeForms';
import {
  useActivateEmployee, useCreateEmployee, useDeactivateEmployee, useResetPassword, useUpdateEmployee, type Employee,
} from './api';

/** Shared by the list and the detail page so both behave the same. */
export function useEmployeeActions() {
  const [editing, setEditing] = useState<Employee | 'new' | null>(null);
  const [resetting, setResetting] = useState<Employee | null>(null);
  const create = useCreateEmployee();
  const update = useUpdateEmployee();
  const activate = useActivateEmployee();
  const deactivate = useDeactivateEmployee();
  const reset = useResetPassword();

  const confirmDeactivate = (e: Employee) =>
    modals.openConfirmModal({
      title: `Deactivate ${e.fullName}?`,
      children: <Text size="sm">They will be signed out within a minute and can no longer sign in or receive new visits. Their visit history is kept.</Text>,
      labels: { confirm: 'Deactivate', cancel: 'Cancel' },
      confirmProps: { color: 'red' },
      onConfirm: () => deactivate.mutate(e.id, {
        onSuccess: ({ openVisitCount }) => {
          notifySuccess(`${e.fullName} deactivated.`);
          if (openVisitCount > 0)
            notifyWarning('Open visits need reassignment',
              `${openVisitCount} open visit(s) are still assigned to ${e.fullName}. Reassign or cancel them under Visits → Needs reassignment.`);
        },
        onError: notifyError,
      }),
    });

  const doActivate = (e: Employee) =>
    activate.mutate(e.id, { onSuccess: () => notifySuccess(`${e.fullName} activated.`), onError: notifyError });

  const menu = (e: Employee) => (
    <Menu position="bottom-end" withinPortal>
      <Menu.Target>
        <ActionIcon variant="subtle" color="gray" aria-label={`Actions for ${e.fullName}`}><IconDots size={18} /></ActionIcon>
      </Menu.Target>
      <Menu.Dropdown>
        <Menu.Item leftSection={<IconPencil size={16} />} onClick={() => setEditing(e)}>Edit</Menu.Item>
        <Menu.Item leftSection={<IconKey size={16} />} onClick={() => setResetting(e)}>Reset password</Menu.Item>
        {e.isActive
          ? <Menu.Item color="red" leftSection={<IconPlayerPause size={16} />} onClick={() => confirmDeactivate(e)}>Deactivate</Menu.Item>
          : <Menu.Item leftSection={<IconPlayerPlay size={16} />} onClick={() => doActivate(e)}>Activate</Menu.Item>}
      </Menu.Dropdown>
    </Menu>
  );

  const dialogs = (
    <>
      <FormModal opened={editing !== null} onClose={() => setEditing(null)} title={editing === 'new' ? 'Register field employee' : 'Edit employee'}>
        {editing !== null && (
          <EmployeeForm
            employee={editing === 'new' ? undefined : editing}
            onCancel={() => setEditing(null)}
            onSubmit={async ({ password, ...details }) => {
              if (editing === 'new') {
                const created = await create.mutateAsync({ ...details, password });
                notifySuccess(`${created.fullName} registered. They can sign in now.`);
              } else {
                await update.mutateAsync({ id: editing.id, body: details });
                notifySuccess('Employee updated.');
              }
              setEditing(null);
            }}
          />
        )}
      </FormModal>
      <FormModal opened={resetting !== null} onClose={() => setResetting(null)} title="Reset password">
        {resetting && (
          <ResetPasswordForm
            employee={resetting}
            onCancel={() => setResetting(null)}
            onSubmit={async (newPassword) => {
              await reset.mutateAsync({ id: resetting.id, newPassword });
              notifySuccess(`Password changed for ${resetting.fullName}.`);
              setResetting(null);
            }}
          />
        )}
      </FormModal>
    </>
  );

  return { startCreate: () => setEditing('new'), menu, dialogs };
}
