import { Component, inject } from '@angular/core';
import { IonApp, IonRouterOutlet } from '@ionic/angular';

import { SbloccoService } from './core/sblocco.service';
import { BloccoComponent } from './pagine/blocco/blocco.component';

@Component({
  selector: 'app-root',
  templateUrl: 'app.component.html',
  imports: [IonApp, IonRouterOutlet, BloccoComponent],
})
export class AppComponent {
  readonly sblocco = inject(SbloccoService);
}
