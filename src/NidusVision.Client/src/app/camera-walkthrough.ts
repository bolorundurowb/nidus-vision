import { Injectable, signal } from '@angular/core';

type WalkthroughState = 'offer' | 'camera' | 'monitor' | 'dismissed' | 'complete';

const storageKey = 'nidus-vision.camera-walkthrough';

@Injectable({ providedIn: 'root' })
export class CameraWalkthrough {
  private readonly current = signal(this.restore());
  readonly state = this.current.asReadonly();

  offerAfterSetup(): void {
    this.set('offer');
  }

  set(state: WalkthroughState): void {
    this.current.set(state);
    try {
      localStorage.setItem(storageKey, state);
    } catch {
      // The guide still works in this session if browser storage is unavailable.
    }
  }

  private restore(): WalkthroughState | null {
    try {
      const saved = localStorage.getItem(storageKey);
      switch (saved) {
        case 'offer':
        case 'camera':
        case 'monitor':
        case 'dismissed':
        case 'complete':
          return saved;
      }
    } catch {
      // Storage can be blocked by browser settings.
    }
    return null;
  }
}
