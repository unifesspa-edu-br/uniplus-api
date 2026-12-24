namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

/// <summary>Cria atos de publicação do resultado da chamada em que está um cadastro fictício.</summary>
internal sealed class PublicacaoDoPreliminarDeTeste
{
    private readonly Guid _fase = Guid.CreateVersion7();
    private readonly CenarioDeDesignacaoParaAutorizacao _cenario;
    private readonly Guid _documento;

    private PublicacaoDoPreliminarDeTeste(CenarioDeDesignacaoParaAutorizacao cenario, EncaminhamentoDaConvocacao encaminhamento, Guid documento)
    {
        _cenario = cenario;
        _documento = documento;
        Encaminhamento = encaminhamento;
    }

    internal EncaminhamentoDaConvocacao Encaminhamento { get; }

    internal static async Task<PublicacaoDoPreliminarDeTeste> DaAvaliacaoAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, AvaliacaoDaConvocacao avaliacao)
    {
        EncaminhamentoDaConvocacao encaminhamento = await cenario.Contexto.EncaminhamentosDaConvocacao
            .SingleAsync(e => e.Id == avaliacao.EncaminhamentoId);
        Guid documento = await cenario.Contexto.Set<DocumentoAPublicar>()
            .Where(d => d.ProcessoSeletivoId == cenario.ProcessoId).Select(static d => d.Id).FirstAsync();
        return new(cenario, encaminhamento, documento);
    }

    /// <summary>O preliminar da chamada; sem banca informada, a publicação é de todas as bancas.</summary>
    internal AtoDoProcesso Preliminar(Guid? chamada = null, Guid? banca = null) =>
        Original(PapelDaPublicacaoPrevista.Preliminar, PublicacaoDoItemDoEdital.PrimeiroCiclo, null, Contexto(chamada, banca));

    /// <summary>O ciclo seguinte, da mesma chamada e da mesma banca do anterior.</summary>
    internal AtoDoProcesso SegundoCiclo(AtoDoProcesso anterior)
    {
        // Um contexto por ato: o objeto do anterior já pertence ao registro dele no banco.
        ContextoDaPublicacao mesmo = anterior.PublicacaoComContexto!.Contexto!;
        return Original(PapelDaPublicacaoPrevista.Preliminar, PublicacaoDoItemDoEdital.PrimeiroCiclo + 1, anterior.Id, Contexto(mesmo.ChamadaId, mesmo.BancaId));
    }

    internal static async Task GravarAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, AtoDoProcesso ato, params ResultadoDaAvaliacao[] resultados)
    {
        await new AtoDoProcessoRepository(cenario.Contexto).AdicionarAsync(ato);
        cenario.Contexto.AddRange(resultados.Cast<object>());
        await cenario.Contexto.SaveChangesAsync();
    }

    internal AtoDoProcesso SemChamada() =>
        Original(PapelDaPublicacaoPrevista.Preliminar, PublicacaoDoItemDoEdital.PrimeiroCiclo, null, null);

    internal AtoDoProcesso Definitivo(AtoDoProcesso preliminar) => Registrar(
        PublicacaoDoItemDoEdital.Original(Item(PapelDaPublicacaoPrevista.Definitivo), PublicacaoDoItemDoEdital.PrimeiroCiclo, null, Contexto(null, null)),
        preliminares: [preliminar.Id]);

    internal AtoDoProcesso Errata(AtoDoProcesso corrigido) =>
        Registrar(PublicacaoDoItemDoEdital.Correcao(Item(PapelDaPublicacaoPrevista.Preliminar)), corrigido.Id);

    private ContextoDaPublicacao Contexto(Guid? chamada, Guid? banca) =>
        new(chamada ?? Encaminhamento.ChamadaId, Encaminhamento.VersaoConfiguracaoId, banca);

    private IdentidadeDoItemDoEdital Item(PapelDaPublicacaoPrevista papel) => IdentidadeDoItemDoEdital.DaFase(_fase, "RESULTADO", papel);

    private AtoDoProcesso Original(PapelDaPublicacaoPrevista papel, int ciclo, Guid? substituida, ContextoDaPublicacao? contexto) =>
        Registrar(PublicacaoDoItemDoEdital.Original(Item(papel), ciclo, substituida, contexto));

    private AtoDoProcesso Registrar(PublicacaoDoItemDoEdital publicacao, Guid? corrigido = null, IReadOnlyList<Guid>? preliminares = null) =>
        AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.CreateVersion7(), _cenario.ProcessoId, publicacao.Item.AtoCodigo, "Resultado", "1/2027",
            new DateOnly(2027, 2, 14), "Responsável", "uni", "processo", _documento, [], publicacao, corrigido,
            corrigido is null ? null : "Correção", PreliminaresDoDefinitivo: preliminares), CadastroComParecerDeTeste.Instante).Value!;
}
