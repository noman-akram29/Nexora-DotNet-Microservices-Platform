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
    <nz-layout class="app-layout">
      <app-header></app-header>
      <nz-content class="app-content">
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
