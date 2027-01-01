// Compile-only draft fixture. Never invoked or included in either released executable.
class DraftControl {
    void Fixture(System.Xml.Serialization.XmlSerializer serializer, System.IO.Stream input) {
        serializer.Deserialize(input);
    }
}
