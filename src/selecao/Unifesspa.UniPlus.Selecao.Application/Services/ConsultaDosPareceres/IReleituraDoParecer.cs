namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>A banca consulta uma inscrição que avalia, com o parecer dela.</summary>
public interface IReleituraDoParecer
{
    /// <summary>Uma inscrição que a banca alcança, com as edições do ENEM e o texto do parecer, seja qual for a banca que o deu.</summary>
    internal Task<Result<ParecerRelidoDto>> RelerAsync(PedidoDeReleitura pedido, CancellationToken ct);
}
