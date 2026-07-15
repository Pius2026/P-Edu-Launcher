using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Threading;

namespace PiusLauncher;

// Minimal WPF-style double animation engine. The original app drives every animation with
// DoubleAnimation(from, to, duration, easing, beginTime); this reproduces those semantics
// (including HandoffBehavior.SnapshotAndReplace: starting a tween on a property cancels the
// previous tween on the same property) on top of a single dispatcher timer.
public static class Tween
{
	public enum EaseMode
	{
		EaseIn,
		EaseOut,
		EaseInOut
	}

	public abstract class Easing
	{
		public EaseMode Mode { get; init; } = EaseMode.EaseIn;

		protected abstract double EaseInCore(double t);

		public double Ease(double t)
		{
			switch (Mode)
			{
				case EaseMode.EaseIn:
					return EaseInCore(t);
				case EaseMode.EaseOut:
					return 1.0 - EaseInCore(1.0 - t);
				default:
					if (t < 0.5)
					{
						return EaseInCore(t * 2.0) * 0.5;
					}
					return (1.0 - EaseInCore((1.0 - t) * 2.0)) * 0.5 + 0.5;
			}
		}
	}

	public sealed class CubicEase : Easing
	{
		protected override double EaseInCore(double t) => t * t * t;
	}

	public sealed class QuadraticEase : Easing
	{
		protected override double EaseInCore(double t) => t * t;
	}

	public sealed class QuinticEase : Easing
	{
		protected override double EaseInCore(double t) => t * t * t * t * t;
	}

	public sealed class SineEase : Easing
	{
		protected override double EaseInCore(double t) => 1.0 - Math.Sin(Math.PI * 0.5 * (1.0 - t));
	}

	public sealed class BackEase : Easing
	{
		public double Amplitude { get; init; } = 1.0;

		protected override double EaseInCore(double t)
		{
			double amplitude = Math.Max(0.0, Amplitude);
			return Math.Pow(t, 3.0) - t * amplitude * Math.Sin(Math.PI * t);
		}
	}

	private sealed class ActiveTween
	{
		public AvaloniaObject Target;
		public AvaloniaProperty<double> Property;
		public double From;
		public double To;
		public double DurationMs;
		public double BeginTimeMs;
		public double ElapsedMs;
		public Easing EasingFunction;
		public Action Completed;
		public bool AutoReverse;
		public bool Forever;
		public bool Reversing;
	}

	private static readonly List<ActiveTween> Tweens = new List<ActiveTween>();

	private static readonly Dictionary<(AvaloniaObject, AvaloniaProperty), ActiveTween> ByTarget = new Dictionary<(AvaloniaObject, AvaloniaProperty), ActiveTween>();

	private static DispatcherTimer _timer;

	private static DateTime _lastTickUtc;

	public static void Animate(AvaloniaObject target, AvaloniaProperty<double> property, double from, double to, int milliseconds, Easing easingFunction, int beginTimeMilliseconds = 0, Action completed = null, bool autoReverse = false, bool forever = false)
	{
		Stop(target, property);
		ActiveTween tween = new ActiveTween
		{
			Target = target,
			Property = property,
			From = from,
			To = to,
			DurationMs = Math.Max(1.0, milliseconds),
			BeginTimeMs = beginTimeMilliseconds,
			EasingFunction = easingFunction,
			Completed = completed,
			AutoReverse = autoReverse,
			Forever = forever
		};
		Tweens.Add(tween);
		ByTarget[(target, property)] = tween;
		if (beginTimeMilliseconds <= 0)
		{
			target.SetValue(property, from);
		}
		EnsureTimer();
	}

	// Mirrors BeginAnimation(property, null): cancels the tween and leaves the current value.
	public static void Stop(AvaloniaObject target, AvaloniaProperty<double> property)
	{
		if (ByTarget.TryGetValue((target, property), out ActiveTween tween))
		{
			Tweens.Remove(tween);
			ByTarget.Remove((target, property));
		}
	}

	private static void EnsureTimer()
	{
		if (_timer == null)
		{
			_timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(12.0)
			};
			_timer.Tick += OnTick;
		}
		if (!_timer.IsEnabled)
		{
			_lastTickUtc = DateTime.UtcNow;
			_timer.Start();
		}
	}

	private static void OnTick(object sender, EventArgs e)
	{
		DateTime now = DateTime.UtcNow;
		double delta = Math.Min(200.0, (now - _lastTickUtc).TotalMilliseconds);
		_lastTickUtc = now;
		if (Tweens.Count == 0)
		{
			_timer.Stop();
			return;
		}
		List<ActiveTween> finished = null;
		foreach (ActiveTween tween in Tweens.ToArray())
		{
			if (!ByTarget.TryGetValue((tween.Target, tween.Property), out ActiveTween current) || !ReferenceEquals(current, tween))
			{
				continue;
			}
			tween.ElapsedMs += delta;
			double active = tween.ElapsedMs - tween.BeginTimeMs;
			if (active < 0.0)
			{
				continue;
			}
			double progress = Math.Clamp(active / tween.DurationMs, 0.0, 1.0);
			double eased = tween.EasingFunction?.Ease(tween.Reversing ? 1.0 - progress : progress) ?? (tween.Reversing ? 1.0 - progress : progress);
			tween.Target.SetValue(tween.Property, tween.From + (tween.To - tween.From) * eased);
			if (progress >= 1.0)
			{
				if (tween.AutoReverse && !tween.Reversing)
				{
					tween.Reversing = true;
					tween.ElapsedMs = tween.BeginTimeMs;
				}
				else if (tween.Forever)
				{
					tween.Reversing = false;
					tween.ElapsedMs = tween.BeginTimeMs;
				}
				else
				{
					(finished ??= new List<ActiveTween>()).Add(tween);
				}
			}
		}
		if (finished != null)
		{
			foreach (ActiveTween tween in finished)
			{
				Tweens.Remove(tween);
				if (ByTarget.TryGetValue((tween.Target, tween.Property), out ActiveTween current) && ReferenceEquals(current, tween))
				{
					ByTarget.Remove((tween.Target, tween.Property));
				}
				tween.Completed?.Invoke();
			}
		}
	}
}
