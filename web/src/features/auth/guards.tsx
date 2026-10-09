import { Navigate, Outlet, useLocation } from 'react-router';
import type { Role } from '../../api/types';
import { ErrorState, LoadingState } from '../../components/QueryStates';
import { homePathFor, useCurrentUser } from './api';

/** Renders child routes only for a signed-in user; otherwise goes to /login and comes back afterwards. */
export function RequireAuth() {
  const location = useLocation();
  const { data: user, isPending, error, refetch } = useCurrentUser();

  if (isPending) return <LoadingState label="Checking your session…" fullPage />;
  if (error) return <ErrorState error={error} onRetry={() => void refetch()} fullPage />;
  if (!user) return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />;
  return <Outlet />;
}

/**
 * Renders child routes only for one role. Someone with the other role is sent to their own home page.
 * Hiding a page is a convenience: the API returns 403 regardless of what the browser shows.
 */
export function RequireRole({ role }: { role: Role }) {
  const { data: user } = useCurrentUser();
  if (!user) return null; // RequireAuth above has already handled this
  if (user.role !== role) return <Navigate to={homePathFor(user.role)} replace />;
  return <Outlet />;
}

/** "/" → the signed-in user's home page. */
export function HomeRedirect() {
  const { data: user } = useCurrentUser();
  return user ? <Navigate to={homePathFor(user.role)} replace /> : null;
}
