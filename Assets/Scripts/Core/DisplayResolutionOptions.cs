namespace InterviewSimulator.Core
{
    public static class DisplayResolutionOptions
    {
        public const int DefaultWidth = 1440;
        public const int DefaultHeight = 900;

        private static readonly int[] Widths = { 1280, 1280, 1440, 1920 };
        private static readonly int[] Heights = { 720, 800, 900, 1080 };

        public static int Count
        {
            get { return Widths.Length; }
        }

        public static bool TryGet(int index, out int width, out int height)
        {
            if (index < 0 || index >= Widths.Length)
            {
                width = 0;
                height = 0;
                return false;
            }
            width = Widths[index];
            height = Heights[index];
            return true;
        }

        public static bool IsSupported(int width, int height)
        {
            for (int i = 0; i < Widths.Length; i++)
            {
                if (Widths[i] == width && Heights[i] == height)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
