import { afterRenderEffect, ChangeDetectionStrategy, Component, ElementRef, inject, signal, untracked, viewChild } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { CameraStore } from './camera.store';
import { CameraApi, ProbeResult, cameraWrite } from './api/camera.api';
import { CameraForm } from './camera-form';
import { AddCameraDialog } from './add-camera.dialog';
import { CameraWalkthrough } from './camera-walkthrough';
import { PageId } from './models';
import { AppIcon, AppIconName } from './ui/app-icon';

@Component({
  changeDetection: ChangeDetectionStrategy.Eager,
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, AppIcon, CameraForm],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private readonly router = inject(Router);
  protected readonly store = inject(CameraStore);
  protected readonly addDialog = inject(AddCameraDialog);
  protected readonly walkthrough = inject(CameraWalkthrough);
  protected readonly sidebarOpen = signal(!matchMedia('(max-width: 40rem)').matches);
  protected readonly page = signal<PageId>('monitor');
  protected readonly loginScreen = signal(false);
  protected readonly probing = signal(false);
  protected readonly saving = signal(false);
  protected readonly probeResult = signal<ProbeResult | null>(null);
  private readonly cameraApi = inject(CameraApi);
  private readonly addForm = viewChild(CameraForm);
  private readonly addModal = viewChild<ElementRef<HTMLDialogElement>>('addModal');
  private readonly walkthroughHeading = viewChild<ElementRef<HTMLElement>>('walkthroughHeading');
  private readonly walkthroughButton = viewChild<ElementRef<HTMLButtonElement>>('walkthroughButton');
  protected readonly nav: ReadonlyArray<{ id: PageId; label: string; path: string; icon: AppIconName }> = [
    { id: 'monitor', label: 'Monitor Center', path: '/monitor', icon: 'layout-grid' },
    { id: 'recordings', label: 'Recordings', path: '/recordings', icon: 'archive' },
    { id: 'cameras', label: 'IP Cameras', path: '/cameras', icon: 'camera' },
    { id: 'settings', label: 'Settings', path: '/settings', icon: 'settings' },
  ];

  constructor() {
    afterRenderEffect({
      write: () => this.addModal()?.nativeElement.showModal(),
    });
    afterRenderEffect({
      write: () => {
        const heading = this.walkthroughHeading();
        this.walkthrough.state();
        this.page();
        if (!untracked(this.addDialog.open)) {
          heading?.nativeElement.focus();
        }
      },
    });

    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd)).subscribe(e => {
      const login = e.urlAfterRedirects.startsWith('/login');
      this.loginScreen.set(login);
      const id = this.nav.find(n => e.urlAfterRedirects.startsWith(n.path))?.id ?? 'monitor';
      this.page.set(id);
      if (!login) {
        void this.store.refresh();
      }
    });
  }

  protected current() {
    return this.nav.find(n => n.id === this.page()) ?? this.nav[0];
  }

  protected async openWalkthroughCamera(): Promise<void> {
    if (this.page() === 'cameras' || await this.router.navigateByUrl('/cameras')) {
      this.walkthrough.set('camera');
      this.addDialog.open.set(true);
    }
  }

  protected endWalkthrough(state: 'dismissed' | 'complete'): void {
    this.walkthrough.set(state);
    this.walkthroughButton()?.nativeElement.focus();
  }

  protected closeAddCamera(): void {
    if (this.saving()) {
      return;
    }
    this.addModal()?.nativeElement.close();
    this.addDialog.open.set(false);
    this.probing.set(false);
    this.probeResult.set(null);
  }

  protected async addCamera(): Promise<void> {
    const form = this.addForm()?.value();
    if (!form || this.saving()) {
      return;
    }
    const message = this.addForm()?.retentionError();
    if (message) {
      this.probeResult.set({ ok: false, message });
      return;
    }
    this.saving.set(true);
    const ok = await this.store.addCamera(cameraWrite({
      ...form,
      retentionDaysOverride: form.retentionDaysOverride ?? undefined,
    }));
    this.saving.set(false);
    if (!ok) {
      this.probeResult.set({ ok: false, message: 'Could not save the camera. Check the server connection and try again.' });
      return;
    }
    this.closeAddCamera();
    if (this.walkthrough.state() === 'camera') {
      this.walkthrough.set('monitor');
    }
    void this.router.navigateByUrl('/cameras');
  }

  protected async testConnection(): Promise<void> {
    const cameraForm = this.addForm();
    if (!cameraForm || this.probing()) {
      return;
    }
    const form = cameraForm.value();
    this.probing.set(true);
    this.probeResult.set(null);
    try {
      const result = await this.cameraApi.probe(cameraWrite({ ...form, name: form.name || 'Probe', retentionDaysOverride: undefined }));
      if (this.addForm() === cameraForm) {
        this.probeResult.set(result);
      }
    } catch {
      if (this.addForm() === cameraForm) {
        this.probeResult.set({ ok: false, message: 'Could not reach the server to test this camera.' });
      }
    } finally {
      if (this.addForm() === cameraForm) {
        this.probing.set(false);
      }
    }
  }
}
