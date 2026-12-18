namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Grava o dado calculado na inscrição que ainda não o tem, como resposta <c>CALCULADA</c> com a data de referência, no
/// formulário que coleta o dado de que ele se calcula (ADR-0181), com o registro no histórico das respostas (ADR-0141). A
/// resposta que já existe prevalece e nada se grava. Tudo entra na transação de quem chama.
/// </summary>
internal sealed class GravacaoDosDadosCalculadosDoEnquadramento(
    UniPlusDbContext dbContext, IInscricaoRepository inscricoes, IHistoricoDaInscricaoRepository historicos,
    IUniPlusEncryptionService encryption, RespostasCifradasLidas cifrasLidas) : IGravacaoDosDadosCalculadosDoEnquadramento
{
    public async Task<IReadOnlyList<Guid>> GravarAsync(
        IReadOnlyList<DadoCalculadoAGravar> calculados, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(calculados);
        ValorGravadoDaResposta valores = new(encryption, cifrasLidas);
        List<Guid> mudaram = [];
        foreach (DadoCalculadoAGravar[] parte in calculados.Chunk(DadosPorConsulta))
        {
            FormulariosDosCalculados formularios = await FormulariosAsync(parte, cancellationToken).ConfigureAwait(false);
            IEnumerable<DadoCalculadoAGravar[]> porInscricao = parte.Where(formularios.FaltaGravar).GroupBy(static c => c.InscricaoId).Select(static g => g.ToArray());
            foreach (DadoCalculadoAGravar[] daInscricao in porInscricao)
            {
                bool naRevisaoLida = await GravarNaInscricaoAsync(valores, formularios, daInscricao, instante, cancellationToken).ConfigureAwait(false);
                if (!naRevisaoLida) mudaram.Add(daInscricao[0].InscricaoId);
            }
        }
        return mudaram;
    }

    /// <summary>Grava os dados de uma inscrição se ela ainda está na revisão lida; senão nada grava e devolve falso.</summary>
    private async Task<bool> GravarNaInscricaoAsync(ValorGravadoDaResposta valores, FormulariosDosCalculados formularios,
        DadoCalculadoAGravar[] daInscricao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (!await inscricoes.TentarAvancarRevisaoAsync(daInscricao[0].InscricaoId, daInscricao[0].RevisaoLida, apenasRascunho: false, cancellationToken).ConfigureAwait(false)) return false;
        foreach (DadoCalculadoAGravar calculado in daInscricao) await GravarAsync(valores, calculado, formularios.Do(calculado), instante, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private const int DadosPorConsulta = 500;

    private async Task<FormulariosDosCalculados> FormulariosAsync(DadoCalculadoAGravar[] calculados, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. calculados.Select(static c => c.InscricaoId).Distinct()];
        string[] codigos = [.. calculados.SelectMany(static c => DerivadosDoSistema.Dependencias[c.DadoCodigo].Append(c.DadoCodigo)).Distinct(StringComparer.Ordinal)];
        var daRaiz = await dbContext.RespostasDaInscricao.AsNoTracking()
            .Where(r => ids.Contains(r.InscricaoId) && r.OcorrenciaId == null && r.RecursoId == null && codigos.Contains(r.DadoCodigo))
            .Join(dbContext.PreenchimentosDoFormulario.AsNoTracking().Where(static p => p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null),
                static r => r.PreenchimentoId, static p => p.Id, static (r, p) => new { r.InscricaoId, r.DadoCodigo, p.Id, p.FaseChave })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(daRaiz.Select(static r => new RespostaNaRaiz(r.InscricaoId, r.DadoCodigo, new(r.Id, r.FaseChave))));
    }

    private async Task GravarAsync(ValorGravadoDaResposta valores, DadoCalculadoAGravar calculado, FormularioDoDado formulario, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        RespostaDaInscricaoRecord linha = await LinhaAsync(valores, calculado, formulario.PreenchimentoId, cancellationToken).ConfigureAwait(false);
        dbContext.RespostasDaInscricao.Add(linha);
        historicos.Adicionar(Historico(linha, calculado, formulario.FaseChave, instante));
    }

    private sealed record FormularioDoDado(Guid PreenchimentoId, string FaseChave);

    private sealed record RespostaNaRaiz(Guid InscricaoId, string DadoCodigo, FormularioDoDado Formulario);

    /// <summary>
    /// As respostas da raiz das inscrições, lidas de uma vez: a do dado calculado que já existe prevalece, e o dado ausente vai
    /// ao formulário que coleta a dependência dele, o de menor identificador quando mais de um a coleta.
    /// </summary>
    private sealed class FormulariosDosCalculados(IEnumerable<RespostaNaRaiz> respostas)
    {
        private readonly ILookup<(Guid, string), FormularioDoDado> _porDado = respostas.ToLookup(static r => (r.InscricaoId, r.DadoCodigo), static r => r.Formulario);

        public bool FaltaGravar(DadoCalculadoAGravar calculado) => !_porDado[(calculado.InscricaoId, calculado.DadoCodigo)].Any();

        public FormularioDoDado Do(DadoCalculadoAGravar calculado) =>
            DerivadosDoSistema.Dependencias[calculado.DadoCodigo].SelectMany(dependencia => _porDado[(calculado.InscricaoId, dependencia)])
                .OrderBy(static f => f.PreenchimentoId).First();
    }

    private static async Task<RespostaDaInscricaoRecord> LinhaAsync(ValorGravadoDaResposta valores, DadoCalculadoAGravar calculado, Guid preenchimentoId, CancellationToken cancellationToken)
    {
        DefinicaoDaResposta definicao = DerivadosDoSistemaInscricao.DefinicoesDasRespostas[calculado.DadoCodigo];
        RespostaDaInscricaoRecord linha = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = calculado.InscricaoId,
            PreenchimentoId = preenchimentoId,
            DadoCodigo = calculado.DadoCodigo,
            Origem = OrigemDaResposta.Calculada,
            Tipo = definicao.Tipo,
            DataDeReferencia = calculado.DataDeReferencia,
        };
        await valores.GravarAsync(linha, calculado.Valor, definicao, null, cancellationToken).ConfigureAwait(false);
        return linha;
    }

    private static HistoricoDaResposta Historico(RespostaDaInscricaoRecord linha, DadoCalculadoAGravar calculado, string faseChave, DateTimeOffset instante) => new()
    {
        InscricaoId = linha.InscricaoId,
        PreenchimentoId = linha.PreenchimentoId,
        FaseChave = faseChave,
        Autoria = AutoriaDoHistorico.Sistema,
        RegistradoEm = instante,
        DadoCodigo = linha.DadoCodigo,
        Operacao = OperacaoDoHistoricoDaResposta.Gravado,
        Origem = OrigemDaResposta.Calculada,
        Tipo = linha.Tipo,
        ValorJson = linha.ValorCifrado is null ? calculado.Valor.GetRawText() : null,
        ValorCifrado = linha.ValorCifrado,
    };
}
