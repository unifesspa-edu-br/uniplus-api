namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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
            julgamento.Encaminhar(banca, cenario.VersaoId, agora).IsSuccess.Should().BeTrue();
        }

        cenario.Contexto.AddRange(inscricao, julgamento);
        await cenario.Contexto.SaveChangesAsync();
        return julgamento;
    }

    /// <summary>Grava a proposta, a votação e a decisão da banca atual, que concluem o julgamento.</summary>
    internal static async Task DecidirAsync(UniPlusDbContext contexto, JulgamentoDeRecurso julgamento, string colunasDaDecisao = "")
    {
        Dictionary<string, Guid> identificadores = Identificadores(julgamento, votacao: Guid.CreateVersion7());
        string decisao = LinhasDoJulgamento.Inserir("propostas_do_julgamento", identificadores, "id={proposta}; numero=1")
            + LinhasDoJulgamento.Inserir("votacoes_do_julgamento", identificadores, "id={votacao}; proposta_id={proposta}")
            + LinhasDoJulgamento.Inserir("decisoes_de_recurso", identificadores,
                $"julgamento_id={{julgamento}}; proposta_id={{proposta}}; votacao_id={{votacao}}; {colunasDaDecisao}");
        await contexto.Database.ExecuteSqlRawAsync(decisao);
    }

    /// <summary>Grava a proposta e a decisão da banca atual sem votação, como onde uma só pessoa decide.</summary>
    internal static async Task DecidirPorUmaSoPessoaAsync(UniPlusDbContext contexto, JulgamentoDeRecurso julgamento, string colunasDaDecisao = "")
    {
        Dictionary<string, Guid> identificadores = Identificadores(julgamento, votacao: null);
        string decisao = LinhasDoJulgamento.Inserir("propostas_do_julgamento", identificadores, "id={proposta}; numero=1")
            + LinhasDoJulgamento.Inserir("decisoes_de_recurso", identificadores,
                $"julgamento_id={{julgamento}}; proposta_id={{proposta}}; votacao_id=NULL; {colunasDaDecisao}");
        await contexto.Database.ExecuteSqlRawAsync(decisao);
    }

    private static Dictionary<string, Guid> Identificadores(JulgamentoDeRecurso julgamento, Guid? votacao)
    {
        Dictionary<string, Guid> identificadores = new(StringComparer.Ordinal)
        {
            ["julgamento"] = julgamento.Id,
            ["encaminhamento"] = (julgamento.EncaminhamentoAtual ?? throw new InvalidOperationException("O julgamento não foi encaminhado.")).Id,
            ["proposta"] = Guid.CreateVersion7(),
        };
        if (votacao is { } id) { identificadores["votacao"] = id; }
        return identificadores;
    }
}
