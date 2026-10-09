import {
  IconBuildingStore, IconChartBar, IconClipboardCheck, IconFileAnalytics, IconMapPin, IconPackage, IconUsers,
} from '@tabler/icons-react';
import type { ComponentType } from 'react';
import type { Role } from '../api/types';

export interface NavItem {
  to: string;
  label: string;
  icon: ComponentType<{ size?: number; stroke?: number }>;
}

/** Each role sees only its own screens. The API enforces the same split with ManagerOnly / EmployeeOnly. */
export const navigation: Record<Role, NavItem[]> = {
  Manager: [
    { to: '/dashboard', label: 'Dashboard', icon: IconChartBar },
    { to: '/visits', label: 'Visits', icon: IconMapPin },
    { to: '/reports', label: 'Reports', icon: IconFileAnalytics },
    { to: '/stores', label: 'Stores', icon: IconBuildingStore },
    { to: '/products', label: 'Products', icon: IconPackage },
    { to: '/employees', label: 'Employees', icon: IconUsers },
  ],
  Employee: [
    { to: '/my/visits', label: 'My visits', icon: IconClipboardCheck },
  ],
};
