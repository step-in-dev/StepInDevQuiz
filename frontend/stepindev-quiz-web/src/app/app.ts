import { Component, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';

/** Online teacher editor shell. Students take tests in stepindev-quiz-player. */
@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  protected readonly title = signal('StepInDev Tests');
}
