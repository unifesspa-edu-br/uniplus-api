namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A participação numa decisão de banca, lida do ato que abriu o prazo. Só se responde que a pessoa não participou quando não há
/// como ela ter estado naquela banca; sem certeza, a participação é desconhecida.
/// </summary>
public abstract class DecisoesDaPessoaNasBancas(LeituraDaPessoaNasBancas leitura) : IDecisoesDaPessoaNoResultado
{
    public abstract TipoMotivoDeDecisao TipoDeDecisao { get; }

    public bool Conhece(ConfiguracaoPublicada configuracao, RecursoContraOResultado recurso) =>
        LugarDaDecisaoDasBancas.Do(configuracao, recurso, TipoDeDecisao) is not null;

    public async Task<ParticipacaoNoResultado> ObterAsync(
        ResultadoRecorrivel resultado, Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(inscricao);
        if (resultado.ChamadaId is not { } chamadaId
            || LugarDaDecisaoDasBancas.Do(resultado.Envelope.Configuracao, resultado.Recurso, TipoDeDecisao) is not { } decisao)
        {
            return ParticipacaoNoResultado.Desconhecida;
        }

        if (resultado.Ato.OcorrenciaDaPublicacao?.BancaId is { } publicada && !decisao.Bancas.Contains(publicada))
        {
            return ParticipacaoNoResultado.NaoParticipou;
        }

        return await NaChamadaAsync(new(resultado.Ato, inscricao.Id, chamadaId, decisao), cancellationToken).ConfigureAwait(false);
    }

    private async Task<ParticipacaoNoResultado> NaChamadaAsync(Procura procura, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas = await leitura
            .LinhasDoAtoAsync(procura.Ato, procura.InscricaoId, cancellationToken).ConfigureAwait(false);

        return linhas.FirstOrDefault(static linha => linha.Origem == OrigemDoResultadoDaAvaliacao.SemEnvio) is { } semEnvio
            ? DeQuemNaoEnviou(procura, semEnvio)
            : await PelasBancasAsync(procura, linhas, cancellationToken).ConfigureAwait(false);
    }

    // Quem não concluiu o envio não foi a banca alguma: a falta é o resultado desfavorável da análise documental, e só dela.
    private ParticipacaoNoResultado DeQuemNaoEnviou(Procura procura, ResultadoPublicadoDaAvaliacao semEnvio) =>
        semEnvio.RepresentaResultadoSemEnvio(TipoDeDecisao)
            ? Participou(procura, desfavoravel: true)
            : ParticipacaoNoResultado.NaoParticipou;

    private async Task<ParticipacaoNoResultado> PelasBancasAsync(
        Procura procura, IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas, CancellationToken cancellationToken)
    {
        Guid[] doTipo = await BancasDoTipoAsync(procura, cancellationToken).ConfigureAwait(false);
        if (doTipo.Length > 1)
        {
            return ParticipacaoNoResultado.Desconhecida;
        }

        if (linhas.SingleOrDefault(linha => (linha.Avaliacao?.BancaId ?? linha.Falta?.BancaId) is { } banca
                && procura.Decisao.Bancas.Contains(banca))
            is { } daBanca)
        {
            return await DaLinhaAsync(procura, daBanca, cancellationToken).ConfigureAwait(false);
        }

        return await SemLinhaAsync(procura, doTipo, linhas.Count, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Guid[]> BancasDoTipoAsync(Procura procura, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> foiPara = await leitura
            .BancasParaOndeFoiAsync(procura.InscricaoId, procura.ChamadaId, cancellationToken).ConfigureAwait(false);

        return [.. foiPara.Where(procura.Decisao.Bancas.Contains)];
    }

    private async Task<ParticipacaoNoResultado> DaLinhaAsync(
        Procura procura, ResultadoPublicadoDaAvaliacao linha, CancellationToken cancellationToken)
    {
        if (linha is { Origem: OrigemDoResultadoDaAvaliacao.Falta, Falta: not null })
            return Participou(procura, desfavoravel: true);
        if (linha is not { Origem: OrigemDoResultadoDaAvaliacao.Parecer, Avaliacao.ParecerId: var parecerId })
        {
            return ParticipacaoNoResultado.Desconhecida;
        }

        bool deferido = await leitura.ParecerDeferidoAsync(parecerId, cancellationToken).ConfigureAwait(false);

        return Participou(procura, desfavoravel: !deferido);
    }

    /// <summary>
    /// Quem foi a uma banca que o ato publica e não tem linha ainda não tem resultado. Na análise documental, o convocado sem
    /// linha e sem banca pode ser quem não enviou os documentos, e por isso também não se diz que ficou de fora.
    /// </summary>
    private async Task<ParticipacaoNoResultado> SemLinhaAsync(
        Procura procura, Guid[] doTipo, int linhasNoAto, CancellationToken cancellationToken)
    {
        if (doTipo is [var banca])
        {
            Guid? publicada = procura.Ato.OcorrenciaDaPublicacao?.BancaId;

            return publicada is null || publicada == banca ? ParticipacaoNoResultado.Desconhecida : ParticipacaoNoResultado.NaoParticipou;
        }

        bool podeNaoTerEnviado = TipoDeDecisao == TipoMotivoDeDecisao.AnaliseDocumental && linhasNoAto == 0
            && await leitura.FoiConvocadaAsync(procura.InscricaoId, procura.ChamadaId, cancellationToken).ConfigureAwait(false);

        return podeNaoTerEnviado ? ParticipacaoNoResultado.Desconhecida : ParticipacaoNoResultado.NaoParticipou;
    }

    private ParticipacaoNoResultado Participou(Procura procura, bool desfavoravel)
    {
        DecisaoContestada contestada = DecisaoContestada.Criar(procura.Decisao.Lugar, TipoDeDecisao, alvo: null, procura.ChamadaId);

        return ParticipacaoNoResultado.Com(new DecisaoDaPessoa(contestada, desfavoravel));
    }

    private sealed record Procura(AtoDoProcesso Ato, Guid InscricaoId, Guid ChamadaId, LugarDaDecisaoDasBancas Decisao);
}
