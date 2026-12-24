namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>A banca relê o parecer que deu sobre uma inscrição.</summary>
public interface IReleituraDoParecer
{
    /// <summary>Uma inscrição com o texto do parecer, só para a banca que o deu.</summary>
    internal Task<Result<ParecerRelidoDto>> RelerAsync(PedidoDeReleitura pedido, CancellationToken ct);
}
