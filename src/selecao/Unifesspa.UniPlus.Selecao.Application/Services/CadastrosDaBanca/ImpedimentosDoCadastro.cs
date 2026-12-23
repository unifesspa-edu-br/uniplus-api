namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

/// <summary>
/// Lê o que impede o parecer e a devolução na banca que decide. A banca que confere e pede reenvio não registra parecer nem devolve cadastro.
/// </summary>
public sealed class ImpedimentosDoCadastro(ImpedimentosDoParecer doParecer, ImpedimentosDaDevolucao daDevolucao)
{
    /// <summary>Para na primeira falha de leitura.</summary>
    /// <returns>O que o registro do parecer e a devolução recusariam; cada um é nulo quando o ato não cabe à banca ou à pessoa.</returns>
    internal async Task<Result<(IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao)>> ListarAsync(
        AtoAutorizadoDaBanca ato, CadastroPermitido cadastro, ConteudoDoCadastro conteudo, CancellationToken cancellationToken)
    {
        if (cadastro.NaVersao.Banca.Tipo.Papel != PapelDaBanca.AvaliaOMerito) return ComEles(null, null);

        Result<IReadOnlyList<ImpedimentoDoParecerDto>?> parecer = await doParecer
            .ListarAsync(ato, cadastro.Leitor, cadastro.Recebido, conteudo, cancellationToken).ConfigureAwait(false);
        if (parecer.IsFailure) return SemEles(parecer.Error!);

        Result<IReadOnlyList<ImpedimentoDoAtoDto>?> devolucao = await daDevolucao
            .ListarAsync(ato, cadastro.Leitor, cadastro.Recebido, cancellationToken).ConfigureAwait(false);
        return devolucao.IsFailure ? SemEles(devolucao.Error!) : ComEles(parecer.Value, devolucao.Value);
    }

    private static Result<(IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao)> ComEles(
        IReadOnlyList<ImpedimentoDoParecerDto>? parecer, IReadOnlyList<ImpedimentoDoAtoDto>? devolucao) =>
        Result<(IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao)>.Success((parecer, devolucao));

    private static Result<(IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao)> SemEles(
        DomainError falha) =>
        Result<(IReadOnlyList<ImpedimentoDoParecerDto>? DoParecer, IReadOnlyList<ImpedimentoDoAtoDto>? DaDevolucao)>.Failure(falha);
}
