import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { AppHeader } from './AppHeader'

vi.mock('../../services/authService', () => ({
  logout: vi.fn(),
}))

vi.mock('../../services/notificationConnection', () => ({
  stopNotificationConnection: vi.fn(),
}))

vi.mock('../../features/notifications/components/NotificationBell', () => ({
  NotificationBell: () => <div data-testid="bell" />,
}))

vi.mock('../../features/notifications/notificationCache', () => ({
  clearNotificationQueryCache: vi.fn(),
}))

vi.mock('../../features/notifications/hooks/useNotificationQuerySync', () => ({
  emitSessionEnded: vi.fn(),
}))

describe('AppHeader student payout account menu', () => {
  it('I: opens /student/payout-account from profile menu', async () => {
    const user = userEvent.setup()
    const client = new QueryClient()
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={['/student/jobs']}>
          <Routes>
            <Route
              path="*"
              element={
                <>
                  <AppHeader name="Ada Student" variant="student" />
                  <div>jobs</div>
                </>
              }
            />
            <Route path="/student/payout-account" element={<div>Payout Account Page</div>} />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    )

    await user.click(screen.getByRole('button', { name: /Ada Student/i }))
    const link = await screen.findByRole('link', { name: /Payout Account/i })
    expect(link).toHaveAttribute('href', '/student/payout-account')
    await user.click(link)
    expect(await screen.findByText('Payout Account Page')).toBeInTheDocument()
  })
})
