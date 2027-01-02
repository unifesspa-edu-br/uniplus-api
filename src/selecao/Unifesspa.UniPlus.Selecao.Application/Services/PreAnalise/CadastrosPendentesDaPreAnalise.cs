namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os cadastros de uma banca numa chamada cuja conclusão ainda se pode cobrar: em análise, de inscrição não cancelada e em banca não
/// encerrada.
/// </summary>
public sealed class CadastrosPendentesDaPreAnalise(
    IAvaliacoesDaConvocacaoRepository avaliacoes, ICadastroDaBancaRepository bancas, IInscricaoRepository inscricoes)
{
    internal async Task<IReadOnlyList<CadastroNaBanca>> ListarAsync(BancaNaChamada banca, CancellationToken cancellationToken)
    {
        // Na banca encerrada, o que o aviso manda fazer é recusado.
        if (await RecusaDaBancaEncerrada.LerAsync(bancas, banca.ProcessoSeletivoId, banca.BancaId, cancellationToken)
            .ConfigureAwait(false) is not null)
        {
            return [];
        }

        IReadOnlyList<CadastroNaBanca> emAnalise =
            await avaliacoes.ListarEmAnaliseNaChamadaAsync(banca, cancellationToken).ConfigureAwait(false);
        return await SemOsDeInscricaoCanceladaAsync(banca.ProcessoSeletivoId, emAnalise, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<CadastroNaBanca>> SemOsDeInscricaoCanceladaAsync(
        Guid processoId, IReadOnlyList<CadastroNaBanca> cadastros, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(processoId,
            [.. cadastros.Select(static cadastro => cadastro.InscricaoId).Distinct()], new(false, false), cancellationToken)
            .ConfigureAwait(false);
        HashSet<Guid> canceladas = [.. resumos
            .Where(static resumo => EstadoDaInscricao.RecusaDaCancelada(resumo.Situacao) is not null)
            .Select(static resumo => resumo.Id)];
        return [.. cadastros.Where(cadastro => !canceladas.Contains(cadastro.InscricaoId))];
    }
}
