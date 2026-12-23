namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;

/// <summary>Confere o pedido de parecer sobre a classificação e adiciona os pareceres à transação atual, todos ou nenhum.</summary>
public interface IEmissaoDosPareceresDaClassificacao
{
    /// <summary>Só se chama com o processo e a banca travados.</summary>
    internal Task<Result<ReciboDosPareceresDto>> EmitirAsync(EmitirPareceresDaClassificacaoCommand command, DateTimeOffset instante, CancellationToken ct);
}
