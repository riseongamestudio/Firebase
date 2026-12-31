namespace RiseOn.Firebase.Crashlytics {
    internal interface ICrashlyticsClient {
        void SetCollection(bool enabled);
        void SetFatal(bool fatal);
    }
}