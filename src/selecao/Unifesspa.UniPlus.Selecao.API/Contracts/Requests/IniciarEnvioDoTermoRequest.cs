namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

/// <param name="TamanhoBytes">O tamanho do PDF que será enviado, até 20 MB.</param>
public sealed record IniciarEnvioDoTermoRequest(long TamanhoBytes);
