namespace Unifesspa.UniPlus.Selecao.Application.Services.ApontamentosDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;

/// <summary>Confere o apontamento de erro e o adiciona à transação atual.</summary>
public interface IRegistroDoApontamentoDeErro
{
    /// <summary>Só se chama com o processo e a banca travados.</summary>
    internal Task<Result<ReciboDoApontamentoDto>> RegistrarAsync(ApontarErroNaClassificacaoCommand command, DateTimeOffset instante, CancellationToken ct);
}
