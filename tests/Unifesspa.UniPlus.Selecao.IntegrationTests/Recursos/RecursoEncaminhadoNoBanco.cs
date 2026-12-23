namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O julgamento do recurso de uma inscrição nova, gravado em um processo publicado que já tem as bancas.</summary>
internal static class RecursoEncaminhadoNoBanco
{
    /// <summary>Grava o julgamento encaminhado a cada uma das bancas, na ordem dada; sem banca, ele fica aguardando.</summary>
    internal static async Task<JulgamentoDeRecurso> GravarAsync(CenarioDeDesignacaoParaAutorizacao cenario, params Guid[] bancas)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, agora);
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            cenario.ProcessoId, inscricao.Id, RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao, agora);
        foreach (Guid banca in bancas)
        {
            julgamento.Encaminhar(banca, cenario.VersaoId, autoria: null, agora).IsSuccess.Should().BeTrue();
        }

        cenario.Contexto.AddRange(inscricao, julgamento);
        await cenario.Contexto.SaveChangesAsync();
        return julgamento;
    }

    /// <summary>Grava a proposta, a votação e a decisão da banca atual, que concluem o julgamento.</summary>
    internal static async Task DecidirAsync(UniPlusDbContext contexto, JulgamentoDeRecurso julgamento)
    {
        Dictionary<string, Guid> identificadores = new(StringComparer.Ordinal)
        {
            ["julgamento"] = julgamento.Id,
            ["encaminhamento"] = julgamento.EncaminhamentoAtual!.Id,
            ["proposta"] = Guid.CreateVersion7(),
            ["votacao"] = Guid.CreateVersion7(),
            ["motivo"] = await GravarMotivoAsync(contexto),
        };
        string decisao = LinhasDoJulgamento.Inserir("propostas_do_julgamento", identificadores, "id={proposta}; numero=1")
            + LinhasDoJulgamento.Inserir("votacoes_do_julgamento", identificadores, "id={votacao}; proposta_id={proposta}")
            + LinhasDoJulgamento.Inserir("decisoes_de_recurso", identificadores, "julgamento_id={julgamento}; proposta_id={proposta}; votacao_id={votacao}");
        await contexto.Database.ExecuteSqlRawAsync(decisao);
    }

    private static async Task<Guid> GravarMotivoAsync(UniPlusDbContext contexto)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.Classificacao.Codigo(),
            $"TESTE_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, SentidoDoMotivo.Favoravel)).Value!;
        contexto.Add(motivo);
        await contexto.SaveChangesAsync();
        return motivo.Id;
    }
}
