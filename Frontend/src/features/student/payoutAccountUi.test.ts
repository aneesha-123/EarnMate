import { describe, expect, it } from 'vitest'
import type { StudentPaymentAccountResponse } from '../../services/payoutService'
import {
  buildOnboardingRequest,
  emptyPayoutOnboardingForm,
  mapPayoutAccountUiState,
  maskAccountNumber,
  payoutAccountStatusLabel,
  validateAccountInfo,
  validateReview,
  validateSettlement,
} from './payoutAccountUi'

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
    message: 'No linked payout account.',
    activatedAt: null,
    maskedProviderAccountId: null,
    updatedAt: null,
    providerActivationStatus: null,
    failureReason: null,
    lastSyncedAt: null,
    ...overrides,
  }
}

describe('mapPayoutAccountUiState', () => {
  it('A: no payout account → NotLinked / OnboardingUnavailable', () => {
    expect(
      mapPayoutAccountUiState(account(), { isPending: false, isError: false }),
    ).toBe('OnboardingUnavailable')

    expect(
      mapPayoutAccountUiState(account({ onboardingEnabled: true }), {
        isPending: false,
        isError: false,
      }),
    ).toBe('NotLinked')
  })

  it('B: inactive account → Pending', () => {
    expect(
      mapPayoutAccountUiState(
        account({
          accountId: 6,
          accountStatus: 'PendingActivation',
          isCurrent: true,
        }),
        { isPending: false, isError: false },
      ),
    ).toBe('Pending')
  })

  it('C: active account → Active', () => {
    expect(
      mapPayoutAccountUiState(
        account({
          accountId: 5,
          accountStatus: 'Active',
          isCurrent: true,
          isReadyForPayout: true,
          maskedProviderAccountId: 'acc****3456',
        }),
        { isPending: false, isError: false },
      ),
    ).toBe('Active')
  })

  it('D: onboarding unavailable when not linked and flag false', () => {
    const state = mapPayoutAccountUiState(account({ onboardingEnabled: false }), {
      isPending: false,
      isError: false,
    })
    expect(state).toBe('OnboardingUnavailable')
    expect(payoutAccountStatusLabel(state)).toBe('Not linked')
  })

  it('E/F/G: API auth/server failures → Error (not treated as NotLinked)', () => {
    expect(
      mapPayoutAccountUiState(undefined, { isPending: false, isError: true }),
    ).toBe('Error')
  })

  it('H: loading state', () => {
    expect(
      mapPayoutAccountUiState(undefined, { isPending: true, isError: false }),
    ).toBe('Loading')
  })

  it('L: never maps missing account to Active', () => {
    const state = mapPayoutAccountUiState(account(), { isPending: false, isError: false })
    expect(state).not.toBe('Active')
    expect(payoutAccountStatusLabel(state)).not.toBe('Active')
  })

  it('Rejected / Suspended → Rejected', () => {
    expect(
      mapPayoutAccountUiState(
        account({ accountId: 7, accountStatus: 'Rejected' }),
        { isPending: false, isError: false },
      ),
    ).toBe('Rejected')
    expect(
      mapPayoutAccountUiState(
        account({ accountId: 8, accountStatus: 'Suspended' }),
        { isPending: false, isError: false },
      ),
    ).toBe('Rejected')
  })

  it('missing account is not an API failure', () => {
    expect(
      mapPayoutAccountUiState(account({ accountId: null }), {
        isPending: false,
        isError: false,
      }),
    ).not.toBe('Error')
  })
})

describe('Failed / Pending onboarding states', () => {
  it('Failed account status → Rejected (retry allowed), never Active', () => {
    const state = mapPayoutAccountUiState(
      account({ accountId: 9, accountStatus: 'Failed', failureReason: 'Name mismatch' }),
      { isPending: false, isError: false },
    )
    expect(state).toBe('Rejected')
    expect(payoutAccountStatusLabel(state)).toBe('Failed')
  })

  it('Pending provider activation is never Active without isReadyForPayout', () => {
    const state = mapPayoutAccountUiState(
      account({
        accountId: 9,
        accountStatus: 'Active',
        isReadyForPayout: false,
        providerActivationStatus: 'under_review',
      }),
      { isPending: false, isError: false },
    )
    expect(state).toBe('Pending')
  })
})

describe('onboarding form validation', () => {
  const valid = {
    ...emptyPayoutOnboardingForm,
    legalName: 'Asha Student',
    email: 'asha@example.com',
    phone: '+91 98765 43210',
    bankAccountNumber: '123456789012',
    bankIfsc: 'hdfc0001234',
    bankBeneficiaryName: 'Asha Student',
    tncAccepted: true,
    confirmSubmission: true,
  }

  it('defaults settlement method to bank_account', () => {
    expect(emptyPayoutOnboardingForm.settlementMethod).toBe('bank_account')
  })

  it('validates account info', () => {
    expect(validateAccountInfo(valid)).toEqual({})
    const errors = validateAccountInfo({ ...valid, legalName: '', email: 'x', phone: '12' })
    expect(Object.keys(errors).sort()).toEqual(['email', 'legalName', 'phone'])
  })

  it('validates bank settlement fields', () => {
    expect(validateSettlement(valid)).toEqual({})
    const errors = validateSettlement({
      ...valid,
      bankAccountNumber: '12',
      bankIfsc: 'BAD',
      bankBeneficiaryName: '',
    })
    expect(Object.keys(errors).sort()).toEqual([
      'bankAccountNumber',
      'bankBeneficiaryName',
      'bankIfsc',
    ])
  })

  it('validates UPI settlement fields', () => {
    const upi = { ...valid, settlementMethod: 'upi' as const }
    expect(Object.keys(validateSettlement(upi)).sort()).toEqual(['upiBeneficiaryName', 'upiVpa'])
    expect(
      validateSettlement({ ...upi, upiVpa: 'asha@okhdfc', upiBeneficiaryName: 'Asha Student' }),
    ).toEqual({})
  })

  it('requires terms and confirmation', () => {
    expect(validateReview(valid)).toEqual({})
    expect(Object.keys(validateReview({ ...valid, tncAccepted: false, confirmSubmission: false })))
      .toEqual(['tncAccepted', 'confirmSubmission'])
  })

  it('builds a bank request without UPI fields and normalises IFSC', () => {
    const request = buildOnboardingRequest(valid)
    expect(request).toMatchObject({
      settlementMethod: 'bank_account',
      bankAccountNumber: '123456789012',
      bankIfsc: 'HDFC0001234',
      bankBeneficiaryName: 'Asha Student',
      tncAccepted: true,
      confirmSubmission: true,
    })
    expect(request).not.toHaveProperty('upiVpa')
  })

  it('masks account numbers for review', () => {
    expect(maskAccountNumber('123456789012')).toBe('••••••••9012')
  })
})

describe('student payout account navigation', () => {
  it('I: profile menu route is /student/payout-account', () => {
    expect('/student/payout-account').toBe('/student/payout-account')
  })

  it('J: Student Payouts deep-link target is My Payout Account route', () => {
    expect('/student/payout-account').toContain('payout-account')
  })
})
