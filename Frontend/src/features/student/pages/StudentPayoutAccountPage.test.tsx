import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { StudentPaymentAccountResponse } from '../../../services/payoutService'
import { StudentPayoutAccountPage } from './StudentPayoutAccountPage'
import { StudentPayoutsPage } from './StudentPayoutsPage'

const getMyPaymentAccount = vi.fn()
const startPayoutAccountOnboarding = vi.fn()
const retryPayoutAccountOnboarding = vi.fn()
const syncPayoutAccountStatus = vi.fn()
const getMyProfile = vi.fn()
const listMyTransfers = vi.fn()

vi.mock('../../../services/payoutService', async () => {
  const actual = await vi.importActual<typeof import('../../../services/payoutService')>(
    '../../../services/payoutService',
  )
  return {
    ...actual,
    getMyPaymentAccount: (...args: unknown[]) => getMyPaymentAccount(...args),
    startPayoutAccountOnboarding: (...args: unknown[]) => startPayoutAccountOnboarding(...args),
    retryPayoutAccountOnboarding: (...args: unknown[]) => retryPayoutAccountOnboarding(...args),
    syncPayoutAccountStatus: (...args: unknown[]) => syncPayoutAccountStatus(...args),
    listMyTransfers: (...args: unknown[]) => listMyTransfers(...args),
  }
})

vi.mock('../../../services/studentService', () => ({
  getMyProfile: (...args: unknown[]) => getMyProfile(...args),
}))

vi.mock('../../../Components/layout/AppHeader', () => ({
  AppHeader: () => <header data-testid="app-header">AppHeader</header>,
}))

vi.mock('../../../services/authService', () => ({
  readApiError: (error: unknown) => {
    if (error && typeof error === 'object' && 'message' in error) {
      return String((error as { message: string }).message)
    }
    return 'Request failed'
  },
}))

function account(
  overrides: Partial<StudentPaymentAccountResponse> = {},
): StudentPaymentAccountResponse {
  return {
    accountId: null,
    provider: 'Razorpay',
    accountStatus: null,
    isCurrent: false,
    isReadyForPayout: false,
    onboardingEnabled: false,
    message: 'No linked payout account. Provider account onboarding is disabled until approved.',
    activatedAt: null,
    maskedProviderAccountId: null,
    updatedAt: null,
    providerActivationStatus: null,
    failureReason: null,
    lastSyncedAt: null,
    ...overrides,
  }
}

function renderPage(initialPath = '/student/payout-account') {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[initialPath]}>
        <Routes>
          <Route path="/student/payout-account" element={<StudentPayoutAccountPage />} />
          <Route path="/student/payouts" element={<StudentPayoutsPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('StudentPayoutAccountPage', () => {
  beforeEach(() => {
    getMyPaymentAccount.mockReset()
    startPayoutAccountOnboarding.mockReset()
    retryPayoutAccountOnboarding.mockReset()
    syncPayoutAccountStatus.mockReset()
    getMyProfile.mockReset()
    getMyProfile.mockResolvedValue({ fullName: '', email: null, phone: null })
    listMyTransfers.mockReset()
    listMyTransfers.mockResolvedValue([])
  })

  afterEach(() => {
    cleanup()
  })

  it('A: shows not linked when student has no payout account', async () => {
    getMyPaymentAccount.mockResolvedValue(account())
    renderPage()
    expect(await screen.findByText('No payout account linked')).toBeInTheDocument()
    expect(screen.getAllByText('Not linked').length).toBeGreaterThan(0)
    expect(screen.queryByText('Payout account connected')).not.toBeInTheDocument()
  })

  it('B: shows pending for inactive account', async () => {
    getMyPaymentAccount.mockResolvedValue(
      account({
        accountId: 6,
        accountStatus: 'PendingActivation',
        isCurrent: true,
        updatedAt: '2026-01-10T10:00:00Z',
      }),
    )
    renderPage()
    expect(await screen.findByText('Account activation pending')).toBeInTheDocument()
    expect(screen.getByText('PendingActivation')).toBeInTheDocument()
  })

  it('C: shows connected for active account with masked id only', async () => {
    getMyPaymentAccount.mockResolvedValue(
      account({
        accountId: 5,
        accountStatus: 'Active',
        isCurrent: true,
        isReadyForPayout: true,
        maskedProviderAccountId: 'acc****3456',
        activatedAt: '2026-01-15T10:00:00Z',
        message: 'Payout account is active.',
      }),
    )
    renderPage()
    expect(await screen.findByText('Payout account connected')).toBeInTheDocument()
    expect(screen.getByText('acc****3456')).toBeInTheDocument()
    expect(screen.queryByText(/acc_ABCDEF/)).not.toBeInTheDocument()
  })

  it('D/K: link opens unavailable modal and does not call onboarding create', async () => {
    getMyPaymentAccount.mockResolvedValue(account({ onboardingEnabled: false }))
    const user = userEvent.setup()
    renderPage()
    const card = (await screen.findByText('No payout account linked')).closest('section')
    expect(card).toBeTruthy()
    await user.click(
      within(card as HTMLElement).getByRole('button', { name: 'Link Payout Account' }),
    )
    expect(
      await screen.findByText(/Payout account linking is not available yet/i),
    ).toBeInTheDocument()
    expect(startPayoutAccountOnboarding).not.toHaveBeenCalled()
    expect(retryPayoutAccountOnboarding).not.toHaveBeenCalled()
    expect(screen.queryByRole('dialog', { name: 'Link payout account' })).not.toBeInTheDocument()
  })

  it('E: 401 surfaces as error state', async () => {
    getMyPaymentAccount.mockRejectedValue(Object.assign(new Error('Unauthorized'), { status: 401 }))
    renderPage()
    expect(await screen.findByText('Account unavailable')).toBeInTheDocument()
    expect(screen.getByText('Unauthorized')).toBeInTheDocument()
  })

  it('F: 403 surfaces as error state', async () => {
    getMyPaymentAccount.mockRejectedValue(Object.assign(new Error('Forbidden'), { status: 403 }))
    renderPage()
    expect(await screen.findByText('Forbidden')).toBeInTheDocument()
  })

  it('G: 500 surfaces as error state', async () => {
    getMyPaymentAccount.mockRejectedValue(
      Object.assign(new Error('Server error'), { status: 500 }),
    )
    renderPage()
    expect(await screen.findByText('Server error')).toBeInTheDocument()
  })

  it('H: shows loading state', async () => {
    getMyPaymentAccount.mockImplementation(() => new Promise(() => undefined))
    renderPage()
    expect(await screen.findByText('Loading payout account…')).toBeInTheDocument()
  })

  it('L: never displays fake Active when account is missing', async () => {
    getMyPaymentAccount.mockResolvedValue(account())
    renderPage()
    await screen.findByText('No payout account linked')
    expect(screen.queryByText('Payout account connected')).not.toBeInTheDocument()
    expect(screen.getAllByText('Not linked').length).toBeGreaterThan(0)
  })
})

describe('StudentPayoutAccountPage onboarding wizard', () => {
  beforeEach(() => {
    getMyPaymentAccount.mockReset()
    startPayoutAccountOnboarding.mockReset()
    retryPayoutAccountOnboarding.mockReset()
    syncPayoutAccountStatus.mockReset()
    getMyProfile.mockReset()
    getMyProfile.mockResolvedValue({
      fullName: 'Asha Student',
      email: 'asha@example.com',
      phone: '9876543210',
    })
    listMyTransfers.mockReset()
    listMyTransfers.mockResolvedValue([])
    localStorage.clear()
    sessionStorage.clear()
  })

  afterEach(() => {
    cleanup()
  })

  async function openWizard(user: ReturnType<typeof userEvent.setup>, label = 'Link Payout Account') {
    await user.click(await screen.findByRole('button', { name: label }))
    return screen.findByRole('dialog', { name: 'Link payout account' })
  }

  async function fillSettlementAndReview(user: ReturnType<typeof userEvent.setup>) {
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    await user.type(screen.getByLabelText('Bank account number'), '123456789012')
    await user.type(screen.getByLabelText('IFSC code'), 'hdfc0001234')
    await user.type(screen.getByLabelText('Beneficiary name'), 'Asha Student')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
  }

  it('opens the wizard (not the unavailable modal) and prefills from profile', async () => {
    getMyPaymentAccount.mockResolvedValue(account({ onboardingEnabled: true }))
    const user = userEvent.setup()
    renderPage()
    const dialog = await openWizard(user)

    expect(within(dialog).getByText('Account info')).toBeInTheDocument()
    expect(screen.queryByText(/Payout account linking is not available yet/i)).not.toBeInTheDocument()
    await waitFor(() => {
      expect(screen.getByLabelText('Full legal name')).toHaveValue('Asha Student')
    })
    expect(screen.getByLabelText('Email')).toHaveValue('asha@example.com')
    expect(screen.getByLabelText('Phone')).toHaveValue('9876543210')
  })

  it('validates each step before advancing', async () => {
    getMyPaymentAccount.mockResolvedValue(account({ onboardingEnabled: true }))
    getMyProfile.mockResolvedValue({ fullName: '', email: null, phone: null })
    const user = userEvent.setup()
    renderPage()
    await openWizard(user)

    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(screen.getByText('Enter your full legal name.')).toBeInTheDocument()
    expect(screen.getByText('Enter a valid email address.')).toBeInTheDocument()

    await user.type(screen.getByLabelText('Full legal name'), 'Asha Student')
    await user.type(screen.getByLabelText('Email'), 'asha@example.com')
    await user.type(screen.getByLabelText('Phone'), '9876543210')
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    // Step 2: bank fields default; invalid values blocked.
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(screen.getByText(/Enter a valid account number/)).toBeInTheDocument()
    expect(screen.getByText(/Enter a valid IFSC code/)).toBeInTheDocument()

    await user.type(screen.getByLabelText('Bank account number'), '123456789012')
    await user.type(screen.getByLabelText('IFSC code'), 'HDFC0001234')
    await user.type(screen.getByLabelText('Beneficiary name'), 'Asha Student')
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    // Step 3: must tick both boxes.
    await user.click(screen.getByRole('button', { name: 'Submit' }))
    expect(screen.getByText('You must accept the terms to continue.')).toBeInTheDocument()
    expect(screen.getByText('Please confirm your details are correct.')).toBeInTheDocument()
    expect(startPayoutAccountOnboarding).not.toHaveBeenCalled()
  })

  it('shows the UPI live-keys note when UPI is chosen', async () => {
    getMyPaymentAccount.mockResolvedValue(account({ onboardingEnabled: true }))
    const user = userEvent.setup()
    renderPage()
    await openWizard(user)
    await waitFor(() => expect(screen.getByLabelText('Full legal name')).toHaveValue('Asha Student'))
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    await user.click(screen.getByRole('button', { name: 'Advanced: use UPI instead' }))
    expect(screen.getByText(/UPI settlement needs Razorpay live keys/)).toBeInTheDocument()
  })

  it('submit success shows Pending (not fake Active) and never stores bank details', async () => {
    getMyPaymentAccount.mockResolvedValue(account({ onboardingEnabled: true }))
    const pending = account({
      accountId: 9,
      accountStatus: 'PendingActivation',
      isCurrent: true,
      isReadyForPayout: false,
      onboardingEnabled: true,
      providerActivationStatus: 'under_review',
      message: 'Submitted to provider.',
    })
    startPayoutAccountOnboarding.mockResolvedValue(pending)
    const user = userEvent.setup()
    renderPage()
    await openWizard(user)
    await waitFor(() => expect(screen.getByLabelText('Full legal name')).toHaveValue('Asha Student'))

    await fillSettlementAndReview(user)
    await user.click(screen.getByLabelText(/I accept the payout provider terms/))
    await user.click(screen.getByLabelText(/I confirm these details are correct/))
    getMyPaymentAccount.mockResolvedValue(pending)
    await user.click(screen.getByRole('button', { name: 'Submit' }))

    expect(await screen.findByText('Submitted — activation pending')).toBeInTheDocument()
    expect(screen.queryByText('Payout account active')).not.toBeInTheDocument()
    expect(screen.queryByText('Payout account connected')).not.toBeInTheDocument()

    expect(startPayoutAccountOnboarding).toHaveBeenCalledTimes(1)
    expect(startPayoutAccountOnboarding.mock.calls[0][0]).toEqual({
      legalName: 'Asha Student',
      email: 'asha@example.com',
      phone: '9876543210',
      settlementMethod: 'bank_account',
      bankAccountNumber: '123456789012',
      bankIfsc: 'HDFC0001234',
      bankBeneficiaryName: 'Asha Student',
      tncAccepted: true,
      confirmSubmission: true,
    })
    expect(retryPayoutAccountOnboarding).not.toHaveBeenCalled()

    // Account query is refetched; page card now shows pending.
    await user.click(screen.getByRole('button', { name: 'Done' }))
    expect(await screen.findByText('Account activation pending')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Sync status' })).toBeInTheDocument()

    expect(JSON.stringify({ ...localStorage })).not.toContain('123456789012')
    expect(JSON.stringify({ ...sessionStorage })).not.toContain('123456789012')
  })

  it('shows API error on submit failure and stays on review step', async () => {
    getMyPaymentAccount.mockResolvedValue(account({ onboardingEnabled: true }))
    startPayoutAccountOnboarding.mockRejectedValue(new Error('Provider rejected the request'))
    const user = userEvent.setup()
    renderPage()
    await openWizard(user)
    await waitFor(() => expect(screen.getByLabelText('Full legal name')).toHaveValue('Asha Student'))
    await fillSettlementAndReview(user)
    await user.click(screen.getByLabelText(/I accept the payout provider terms/))
    await user.click(screen.getByLabelText(/I confirm these details are correct/))
    await user.click(screen.getByRole('button', { name: 'Submit' }))

    expect(await screen.findByText('Provider rejected the request')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Submit' })).toBeInTheDocument()
    expect(screen.queryByText('Payout account active')).not.toBeInTheDocument()
  })

  it('Failed result allows retry through the retry endpoint', async () => {
    getMyPaymentAccount.mockResolvedValue(account({ onboardingEnabled: true }))
    const failed = account({
      accountId: 9,
      accountStatus: 'Failed',
      isCurrent: true,
      onboardingEnabled: true,
      failureReason: 'IFSC could not be verified',
    })
    startPayoutAccountOnboarding.mockResolvedValue(failed)
    retryPayoutAccountOnboarding.mockResolvedValue(
      account({
        accountId: 9,
        accountStatus: 'PendingActivation',
        isCurrent: true,
        onboardingEnabled: true,
      }),
    )
    const user = userEvent.setup()
    renderPage()
    await openWizard(user)
    await waitFor(() => expect(screen.getByLabelText('Full legal name')).toHaveValue('Asha Student'))
    await fillSettlementAndReview(user)
    await user.click(screen.getByLabelText(/I accept the payout provider terms/))
    await user.click(screen.getByLabelText(/I confirm these details are correct/))
    await user.click(screen.getByRole('button', { name: 'Submit' }))

    expect(await screen.findByText('Account not accepted', { selector: 'h3' })).toBeInTheDocument()
    expect(screen.getAllByText(/IFSC could not be verified/).length).toBeGreaterThan(0)

    await user.click(screen.getByRole('button', { name: 'Retry' }))
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    await user.click(screen.getByLabelText(/I accept the payout provider terms/))
    await user.click(screen.getByLabelText(/I confirm these details are correct/))
    await user.click(screen.getByRole('button', { name: 'Submit' }))

    expect(await screen.findByText('Submitted — activation pending')).toBeInTheDocument()
    expect(retryPayoutAccountOnboarding).toHaveBeenCalledTimes(1)
    expect(startPayoutAccountOnboarding).toHaveBeenCalledTimes(1)
  })

  it('Rejected account card offers retry wizard that uses the retry endpoint', async () => {
    getMyPaymentAccount.mockResolvedValue(
      account({
        accountId: 9,
        accountStatus: 'Failed',
        onboardingEnabled: true,
        failureReason: 'Name mismatch',
      }),
    )
    retryPayoutAccountOnboarding.mockResolvedValue(
      account({ accountId: 9, accountStatus: 'PendingActivation', onboardingEnabled: true }),
    )
    const user = userEvent.setup()
    renderPage()
    expect(await screen.findByText('Name mismatch')).toBeInTheDocument()
    await openWizard(user, 'Retry payout setup')
    await waitFor(() => expect(screen.getByLabelText('Full legal name')).toHaveValue('Asha Student'))
    await fillSettlementAndReview(user)
    await user.click(screen.getByLabelText(/I accept the payout provider terms/))
    await user.click(screen.getByLabelText(/I confirm these details are correct/))
    await user.click(screen.getByRole('button', { name: 'Submit' }))
    expect(await screen.findByText('Submitted — activation pending')).toBeInTheDocument()
    expect(retryPayoutAccountOnboarding).toHaveBeenCalledTimes(1)
    expect(startPayoutAccountOnboarding).not.toHaveBeenCalled()
  })

  it('Pending account: Sync status calls sync and never fakes Active', async () => {
    getMyPaymentAccount.mockResolvedValue(
      account({ accountId: 6, accountStatus: 'PendingActivation', isCurrent: true }),
    )
    syncPayoutAccountStatus.mockResolvedValue(
      account({
        accountId: 6,
        accountStatus: 'PendingActivation',
        isCurrent: true,
        lastSyncedAt: '2026-02-01T10:00:00Z',
      }),
    )
    const user = userEvent.setup()
    renderPage()
    await user.click(await screen.findByRole('button', { name: 'Sync status' }))
    expect(
      await screen.findByText('Status synced with the payout provider.'),
    ).toBeInTheDocument()
    expect(syncPayoutAccountStatus).toHaveBeenCalledTimes(1)
    expect(screen.queryByText('Payout account connected')).not.toBeInTheDocument()
  })

  it('Pending account: sync failure shows error', async () => {
    getMyPaymentAccount.mockResolvedValue(
      account({ accountId: 6, accountStatus: 'PendingActivation', isCurrent: true }),
    )
    syncPayoutAccountStatus.mockRejectedValue(new Error('Provider unavailable'))
    const user = userEvent.setup()
    renderPage()
    await user.click(await screen.findByRole('button', { name: 'Sync status' }))
    expect(await screen.findByText('Provider unavailable')).toBeInTheDocument()
  })
})

describe('StudentPayoutsPage link', () => {
  afterEach(() => {
    cleanup()
  })

  it('J: My Payout Account opens payout-account route', async () => {
    getMyPaymentAccount.mockResolvedValue(account())
    listMyTransfers.mockResolvedValue([])
    renderPage('/student/payouts')

    const link = await screen.findByRole('link', { name: 'My Payout Account' })
    expect(link).toHaveAttribute('href', '/student/payout-account')

    // Also assert the empty-account CTA points at the same screen.
    expect(
      await screen.findByRole('link', { name: 'Open My Payout Account' }),
    ).toHaveAttribute('href', '/student/payout-account')
  })
})
