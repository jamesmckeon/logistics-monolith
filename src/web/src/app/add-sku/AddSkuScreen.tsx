import { useMsal } from '@azure/msal-react'
import { Spinner, Title2, makeStyles, tokens } from '@fluentui/react-components'
import { useQuery } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useReportAccessProblem } from '../layout/accessProblem'
import { LoadFailed } from '../layout/LoadFailed'
import { MessageCard } from '../layout/MessageCard'
import { getOwners } from './masterDataApi'
import { SkuForm } from './SkuForm'

const useStyles = makeStyles({
  card: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalL,
    width: '100%',
    maxWidth: '560px',
    padding: tokens.spacingHorizontalXXL,
    backgroundColor: tokens.colorNeutralBackground1,
    borderRadius: tokens.borderRadiusLarge,
    boxShadow: tokens.shadow4,
  },
})

/** Adds a SKU to the item master for one of the owners the signed-in person may act for (#89). */
export function AddSkuScreen() {
  const styles = useStyles()
  const { instance } = useMsal()
  const reportAccessProblem = useReportAccessProblem()
  const owners = useQuery({ queryKey: ['owners'], queryFn: () => getOwners(instance) })

  useEffect(() => {
    const kind = owners.error?.kind

    if (kind === 'signInExpired' || kind === 'noAccess') {
      reportAccessProblem(kind)
    }
  }, [owners.error, reportAccessProblem])

  if (owners.data?.length === 0) {
    return (
      <MessageCard
        title="You can't add SKUs for any owner"
        message="Your account isn't set up for any owner. Ask your administrator for access."
      />
    )
  }

  // Try again shows the spinner again while the owners reload
  const loadFailure = owners.error?.kind === 'didNotRespond' && !owners.isFetching ? owners.error : null

  return (
    <section className={styles.card} aria-labelledby="add-sku-title">
      <Title2 as="h1" id="add-sku-title">Add SKU</Title2>
      {owners.data === undefined && loadFailure === null && (
        <Spinner size="tiny" labelPosition="after" label="Loading owners…" />
      )}
      {loadFailure !== null && (
        <LoadFailed
          message="Throughline didn't respond, so the owners couldn't be loaded."
          reference={loadFailure.reference}
          onTryAgain={() => void owners.refetch()}
        />
      )}
      {owners.data !== undefined && <SkuForm owners={owners.data} />}
    </section>
  )
}
