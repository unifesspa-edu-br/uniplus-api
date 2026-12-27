namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

/// <summary>Configuração da geração do documento do resultado; opcional, com padrão. A duração se escreve como <c>hh:mm:ss</c>.</summary>
public sealed class GeracaoDoDocumentoDoResultadoOptions
{
    public const string SectionName = "GeracaoDoDocumentoDoResultado";

    public static readonly TimeSpan PrazoMinimoAceito = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan PrazoMaximoAceito = TimeSpan.FromHours(24);

    /// <summary>Quanto a geração pode durar desde o pedido, incluída a espera na fila. Depois disso ela é considerada falha.</summary>
    public TimeSpan PrazoMaximo { get; set; } = TimeSpan.FromMinutes(60);
}
