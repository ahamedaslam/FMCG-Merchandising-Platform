import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { IsoInstant, Paged } from '../../api/types';

/** Mirrors EmployeeDto (Features/Employees/EmployeeDtos.cs). No credentials, ever. */
export interface Employee {
  id: string;
  fullName: string;
  email: string;
  phoneNumber: string | null;
  isActive: boolean;
  createdAt: IsoInstant;
  updatedAt: IsoInstant;
}

export interface EmployeeDetails {
  employee: Employee;
  openVisitCount: number;
  submittedVisitCount: number;
}

export interface CreateEmployeeRequest { fullName: string; email: string; phoneNumber: string | null; password: string }
export interface UpdateEmployeeRequest { fullName: string; email: string; phoneNumber: string | null }

export interface EmployeeListParams { search?: string; isActive?: boolean; page?: number; pageSize?: number }

export const employeeKeys = {
  all: ['employees'] as const,
  list: (params: EmployeeListParams) => ['employees', 'list', params] as const,
  detail: (id: string) => ['employees', 'detail', id] as const,
};

export function useEmployees(params: EmployeeListParams, options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: employeeKeys.list(params),
    queryFn: ({ signal }) => api<Paged<Employee>>('/api/employees', { query: { ...params }, signal }),
    placeholderData: keepPreviousData,
    enabled: options.enabled,
  });
}

export function useEmployee(id: string) {
  return useQuery({
    queryKey: employeeKeys.detail(id),
    queryFn: ({ signal }) => api<EmployeeDetails>(`/api/employees/${id}`, { signal }),
  });
}

function useEmployeeMutation<TVars, TResult>(fn: (vars: TVars) => Promise<TResult>) {
  const queryClient = useQueryClient();
  return useMutation({ mutationFn: fn, onSuccess: () => queryClient.invalidateQueries({ queryKey: employeeKeys.all }) });
}

export const useCreateEmployee = () =>
  useEmployeeMutation((body: CreateEmployeeRequest) => api<Employee>('/api/employees', { method: 'POST', body }));

export const useUpdateEmployee = () =>
  useEmployeeMutation(({ id, body }: { id: string; body: UpdateEmployeeRequest }) =>
    api<Employee>(`/api/employees/${id}`, { method: 'PUT', body }));

export const useActivateEmployee = () =>
  useEmployeeMutation((id: string) => api<Employee>(`/api/employees/${id}/activate`, { method: 'POST' }));

export const useDeactivateEmployee = () =>
  useEmployeeMutation((id: string) =>
    api<{ employee: Employee; openVisitCount: number }>(`/api/employees/${id}/deactivate`, { method: 'POST' }));

export const useResetPassword = () =>
  useMutation({
    mutationFn: ({ id, newPassword }: { id: string; newPassword: string }) =>
      api<void>(`/api/employees/${id}/reset-password`, { method: 'POST', body: { newPassword } }),
  });
