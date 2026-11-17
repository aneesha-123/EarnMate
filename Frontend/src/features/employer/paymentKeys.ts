export const paymentKeys = {
  all: ['payments'] as const,
  byShift: (shiftId: number) => ['payments', 'shift', shiftId] as const,
  one: (paymentId: number) => ['payments', paymentId] as const,
  refunds: (paymentId: number) => ['payments', paymentId, 'refunds'] as const,
}
