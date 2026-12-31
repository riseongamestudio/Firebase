using System;

namespace RiseOn.Firebase.Crashlytics {
    internal interface ICrashlyticsClient {
        void SetCollection(bool enabled);
        void SetFatal(bool fatal);
        void Log(string message);
        void ReportException(Exception exception);
        void SetKey(string key, string value);
        void SetUserId(string id);
    }
}