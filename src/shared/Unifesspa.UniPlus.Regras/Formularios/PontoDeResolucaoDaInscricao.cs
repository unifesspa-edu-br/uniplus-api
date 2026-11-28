namespace Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O código com que o catálogo situa na inscrição o dado que o candidato informa ao se inscrever: é o código da fase de
/// inscrição no catálogo das fases e o ponto de resolução dos dados do candidato. No processo, ele não aponta a fase deste
/// código, e sim a fase que ancora o período de inscrição, a primeira entre as que coletam inscrição (UNI-REQ-0151).
/// </summary>
public static class PontoDeResolucaoDaInscricao
{
    public const string Codigo = "INSCRICAO";
}
