import { useEffect, useId, useRef, useState } from 'react'
import { Html5Qrcode, Html5QrcodeScannerState } from 'html5-qrcode'

type StudentQrScannerProps = {
  busy: boolean
  onScan: (token: string) => void
  onClose: () => void
}

async function safeStop(scanner: Html5Qrcode) {
  try {
    const state = scanner.getState()
    if (state === Html5QrcodeScannerState.SCANNING || state === Html5QrcodeScannerState.PAUSED) {
      await scanner.stop()
    }
  } catch {
    /* already stopped or never started */
  }

  try {
    scanner.clear()
  } catch {
    /* reader node may already be gone */
  }
}

export default function StudentQrScanner({ busy, onScan, onClose }: StudentQrScannerProps) {
  const reactId = useId().replace(/:/g, '')
  const readerId = `earnmate-student-qr-reader-${reactId}`
  const handledRef = useRef(false)
  const onScanRef = useRef(onScan)
  const busyRef = useRef(busy)
  const [cameraError, setCameraError] = useState('')
  const [starting, setStarting] = useState(true)

  onScanRef.current = onScan
  busyRef.current = busy

  useEffect(() => {
    let cancelled = false
    let scanner: Html5Qrcode | null = null
    let startPromise: Promise<void> | null = null

    const start = async () => {
      setCameraError('')
      setStarting(true)

      const config = { fps: 8, qrbox: { width: 240, height: 240 } }

      const tryStart = async (cameraConfig: string | MediaTrackConstraints) => {
        const next = new Html5Qrcode(readerId)
        scanner = next
        const onDecoded = (decoded: string) => {
          if (cancelled || handledRef.current || busyRef.current) return
          const token = decoded.trim()
          if (!token) return
          handledRef.current = true
          void safeStop(next).finally(() => {
            if (!cancelled) onScanRef.current(token)
          })
        }
        try {
          await next.start(cameraConfig, config, onDecoded, () => undefined)
        } catch (error) {
          await safeStop(next)
          if (scanner === next) scanner = null
          throw error
        }
      }

      try {
        // Prefer rear camera on phones; fall back for laptops that only have a front webcam.
        const attempts: Array<string | MediaTrackConstraints> = [
          { facingMode: 'environment' },
          { facingMode: 'user' },
        ]
        let lastError: unknown
        let started = false

        for (const attempt of attempts) {
          if (cancelled) return
          try {
            await tryStart(attempt)
            started = true
            break
          } catch (error) {
            lastError = error
          }
        }

        if (!started && !cancelled) {
          const cameras = await Html5Qrcode.getCameras()
          if (!cameras.length) {
            throw lastError instanceof Error
              ? lastError
              : new Error('Requested device not found')
          }
          await tryStart(cameras[0].id)
          started = true
        }

        if (cancelled) {
          if (scanner) await safeStop(scanner)
          return
        }
        if (!started) {
          throw lastError instanceof Error ? lastError : new Error('Camera could not be started')
        }
        setStarting(false)
      } catch (error) {
        if (cancelled) {
          if (scanner) await safeStop(scanner)
          return
        }
        setStarting(false)
        const message = error instanceof Error ? error.message : String(error)
        if (/NotAllowedError|Permission|denied/i.test(message)) {
          setCameraError(
            'Camera permission is required to scan student QR codes. Allow camera access and try again.',
          )
          return
        }
        if (/NotFoundError|Requested device not found|no camera|OverconstrainedError/i.test(message)) {
          setCameraError('No camera was found on this device.')
          return
        }
        setCameraError('Camera could not be started. Check browser permissions and try again.')
      }
    }

    startPromise = start()

    return () => {
      cancelled = true
      const active = scanner
      void (async () => {
        await startPromise?.catch(() => undefined)
        if (active) await safeStop(active)
      })()
    }
  }, [readerId])

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 px-4">
      <div className="w-full max-w-md rounded-3xl border border-brand-100 bg-white p-5 shadow-xl">
        <div className="flex items-start justify-between gap-3">
          <div>
            <h2 className="text-lg font-extrabold text-slate-900">Scan Student QR</h2>
            <p className="mt-1 text-xs font-semibold text-slate-500">
              Point the camera at the student’s check-in QR. Camera access is requested by the browser.
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            disabled={busy}
            className="cursor-pointer rounded-xl border border-slate-200 px-3 py-1.5 text-xs font-bold text-slate-600 disabled:cursor-not-allowed disabled:opacity-60"
          >
            Close
          </button>
        </div>

        <div className="mt-4 overflow-hidden rounded-2xl border border-brand-100 bg-brand-50">
          <div id={readerId} className="min-h-64 w-full overflow-hidden" />
        </div>

        {starting && !cameraError && (
          <p className="mt-3 text-center text-xs font-semibold text-slate-500">Requesting camera permission…</p>
        )}
        {busy && <p className="mt-3 text-center text-xs font-semibold text-brand-700">Checking student in…</p>}
        {cameraError && <p className="mt-3 text-center text-xs font-semibold text-rose-600">{cameraError}</p>}
      </div>
    </div>
  )
}
