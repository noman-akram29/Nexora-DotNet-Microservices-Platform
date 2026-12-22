import { Component, inject, ChangeDetectionStrategy } from '@angular/core';

import { RouterOutlet } from '@angular/router';
import { NzLayoutModule } from 'ng-zorro-antd/layout';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { HeaderComponent } from '../header/header.component';
import { LoadingService } from '../../core/services/loading.service';

@Component({
    selector: 'app-main-layout',
    imports: [
    RouterOutlet,
    NzLayoutModule,
    NzSpinModule,
    HeaderComponent
],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `
    <nz-layout style="min-height:100vh;">
      <app-header></app-header>
      <nz-content style="background:#f5f5f5;">
        <router-outlet></router-outlet>
      </nz-content>
    </nz-layout>

    @if (loadingService.loading()) {
      <div class="loading-overlay">
        <nz-spin nzSize="large"></nz-spin>
      </div>
    }
  `
})
export class MainLayoutComponent {
  readonly loadingService = inject(LoadingService);
}
