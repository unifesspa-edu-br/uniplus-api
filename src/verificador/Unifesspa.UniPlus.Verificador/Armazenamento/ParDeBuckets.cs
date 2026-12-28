namespace Unifesspa.UniPlus.Verificador.Armazenamento;

/// <summary>O bucket de envio (quarentena) e o definitivo por onde passa um arquivo.</summary>
public sealed record ParDeBuckets(string Envios, string Arquivos);
