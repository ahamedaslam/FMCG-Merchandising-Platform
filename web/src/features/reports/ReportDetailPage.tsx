import { Alert, Anchor, Breadcrumbs, Button, Group, Text } from '@mantine/core';
import { IconLock, IconMapPin, IconPrinter } from '@tabler/icons-react';
import { Link, useParams } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { ErrorState, LoadingState } from '../../components/QueryStates';
import { formatDate, formatDateTime } from '../../components/format';
import { IssuesList, ProductChecksTable, VisitOverview, VisitTexts } from '../visits/VisitSections';
import { useReport } from './api';

/** One submitted report (scenario step 13). Everything here is read-only. */
export function ReportDetailPage() {
  const id = Number(useParams().id);
  const report = useReport(id);

  if (report.isPending) return <LoadingState />;
  if (report.isError) return <ErrorState error={report.error} onRetry={() => void report.refetch()} />;
  const v = report.data;
  const outOfStock = v.productChecks.filter((c) => c.stockStatus === 'OutOfStock').length;
  const low = v.productChecks.filter((c) => c.stockStatus === 'LowStock').length;

  return (
    <>
      <Breadcrumbs mb="sm" className="no-print">
        <Anchor component={Link} to="/reports" size="sm">Reports</Anchor>
        <Text size="sm">Report #{v.id}</Text>
      </Breadcrumbs>
      <PageHeader
        title={`${v.store.name} · ${formatDate(v.plannedDate)}`}
        description={`Visit report by ${v.employee.fullName}. ${v.productChecks.length} products checked: ${outOfStock} out of stock, ${low} low stock, ${v.issues.length} issue${v.issues.length === 1 ? '' : 's'}.`}
        actions={
          <Group gap="sm" className="no-print">
            <Button variant="default" component={Link} to={`/visits/${v.id}`} leftSection={<IconMapPin size={16} />}>Visit</Button>
            <Button variant="default" leftSection={<IconPrinter size={16} />} onClick={() => window.print()}>Print</Button>
          </Group>
        }
      />
      <Alert color="teal" icon={<IconLock size={18} />} title="Submitted report" role="status" mb="md">
        Submitted {formatDateTime(v.submittedAt)}. A submitted report is locked and kept permanently.
      </Alert>
      <VisitOverview visit={v} />
      <VisitTexts visit={v} />
      <ProductChecksTable visit={v} />
      <IssuesList visit={v} />
    </>
  );
}
