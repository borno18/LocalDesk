export interface SurfaceRect { left: number; top: number; width: number; height: number }
export interface Coords { x: number; y: number }

// Coordinates belong to the contained video image, excluding black bars.
export function videoCoordinates(rect: SurfaceRect, videoWidth: number, videoHeight: number,
  clientX: number, clientY: number): Coords | null {
  if (!rect.width || !rect.height || !videoWidth || !videoHeight) return null;
  const scale = Math.min(rect.width / videoWidth, rect.height / videoHeight);
  const width = videoWidth * scale;
  const height = videoHeight * scale;
  const left = rect.left + (rect.width - width) / 2;
  const top = rect.top + (rect.height - height) / 2;
  const x = (clientX - left) / width;
  const y = (clientY - top) / height;
  return x >= 0 && x <= 1 && y >= 0 && y <= 1 ? { x, y } : null;
}

export class NativeTouchController {
  private contacts = new Map<number, { id: number; coords: Coords }>();
  private send: (message: object) => void;
  constructor(send: (message: object) => void) { this.send = send; }
  get active() { return this.contacts.size > 0; }
  down(pointerId: number, coords: Coords) {
    if (this.contacts.has(pointerId) || this.contacts.size >= 10) return false;
    const used = new Set([...this.contacts.values()].map(c => c.id));
    let id = 1;
    while (used.has(id)) id++;
    this.contacts.set(pointerId, { id, coords });
    this.send({ type: 'touch.contact', id, ...coords, state: 'down' });
    return true;
  }
  move(pointerId: number, coords: Coords) {
    const contact = this.contacts.get(pointerId);
    if (!contact) return;
    contact.coords = coords;
    this.send({ type: 'touch.contact', id: contact.id, ...coords, state: 'move' });
  }
  up(pointerId: number, cancelled = false) {
    const contact = this.contacts.get(pointerId);
    if (!contact) return;
    this.send({ type: 'touch.contact', id: contact.id, ...contact.coords, state: cancelled ? 'cancel' : 'up' });
    this.contacts.delete(pointerId);
  }
  release() {
    for (const id of this.contacts.keys()) this.up(id, true);
    this.send({ type: 'input.release' });
  }
}
