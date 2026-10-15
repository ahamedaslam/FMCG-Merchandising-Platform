import type { RouteObject } from 'react-router';
import { HomeRedirect, RequireAuth, RequireRole } from '../features/auth/guards';
import { LoginPage } from '../features/auth/LoginPage';
import { AppLayout } from './AppLayout';
import { NotFoundPage } from './pages';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { ReportDetailPage } from '../features/reports/ReportDetailPage';
import { ReportsPage } from '../features/reports/ReportsPage';
import { EmployeeDetailPage } from '../features/employees/EmployeeDetailPage';
import { EmployeesPage } from '../features/employees/EmployeesPage';
import { ProductImportPage } from '../features/products/ProductImportPage';
import { ProductsPage } from '../features/products/ProductsPage';
import { StoresPage } from '../features/stores/StoresPage';
import { AssignVisitPage } from '../features/visits/AssignVisitPage';
import { VisitDetailPage } from '../features/visits/VisitDetailPage';
import { VisitsPage } from '../features/visits/VisitsPage';
import { MyVisitPage } from '../features/myVisits/MyVisitPage';
import { MyVisitsPage } from '../features/myVisits/MyVisitsPage';

/** Exported so tests can mount the real route tree in a memory router. */
export const routes: RouteObject[] = [
  { path: '/login', element: <LoginPage /> },
  {
    element: <RequireAuth />,
    children: [
      {
        element: <AppLayout />,
        children: [
          { index: true, element: <HomeRedirect /> },
          {
            element: <RequireRole role="Manager" />,
            children: [
              { path: 'dashboard', element: <DashboardPage /> },
              { path: 'visits', element: <VisitsPage /> },
              { path: 'visits/new', element: <AssignVisitPage /> },
              { path: 'visits/:id', element: <VisitDetailPage /> },
              { path: 'reports', element: <ReportsPage /> },
              { path: 'reports/:id', element: <ReportDetailPage /> },
              { path: 'stores', element: <StoresPage /> },
              { path: 'products', element: <ProductsPage /> },
              { path: 'products/import', element: <ProductImportPage /> },
              { path: 'employees', element: <EmployeesPage /> },
              { path: 'employees/:id', element: <EmployeeDetailPage /> },
            ],
          },
          {
            element: <RequireRole role="Employee" />,
            children: [
              { path: 'my/visits', element: <MyVisitsPage /> },
              { path: 'my/visits/:id', element: <MyVisitPage /> },
            ],
          },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
];
