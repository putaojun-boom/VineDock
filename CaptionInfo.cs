namespace VineDock
{
	internal struct CaptionInfo
	{
		public int X;

		public int Y;

		public int W;

		public int H;

		public int DeadFrom;

		public int Dpi;

		public bool Active;

		public bool Maximized;

		public bool CanMin;

		public bool CanMax;

		public bool Dark;

		public bool Square;

		public string Title;

		public bool SameAs(CaptionInfo o)
		{
			if (X == o.X && Y == o.Y && W == o.W && H == o.H && DeadFrom == o.DeadFrom && Dpi == o.Dpi && Active == o.Active && Maximized == o.Maximized && CanMin == o.CanMin && CanMax == o.CanMax && Dark == o.Dark && Square == o.Square)
			{
				return Title == o.Title;
			}
			return false;
		}
	}
}
