namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>As nove tabelas voltam ao julgamento com as partes nos lugares certos.</summary>
[Trait("Category", "Integration")]
public sealed class LeituraDoJulgamentoGravadoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "O julgamento decidido volta com o recurso, o encaminhamento, as propostas e a decisão")]
    public async Task JulgamentoDecidido_VoltaComAsPartes()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        JulgamentoDeRecurso julgamento = await LerAsync(cenario, "julgamento");

        julgamento.Contestada.Should().Be(CenarioDoRecursoGravado.Classificacao);
        julgamento.Recursos.Should().ContainSingle().Which.DecisaoRecorridaId.Should().Be(cenario.Identificadores["decisaoRecorrida"]);
        julgamento.EncaminhamentoAtual!.VersaoRegenteId.Should().Be(cenario.Identificadores["versao"]);
        julgamento.Propostas.Should().HaveCount(2);
        julgamento.PropostaAtual!.Id.Should().Be(cenario.Identificadores["proposta"]);
        (julgamento.Decisao!.Sentido, julgamento.Decisao.MotivoId).Should().Be((SentidoDoMotivo.Favoravel, cenario.Identificadores["motivo"]));
        julgamento.Decisao.Justificativa.ParaBytes().Should().Equal(1);
    }

    [Fact(DisplayName = "A proposta votada volta com a nota, o voto e a contagem, e a devolvida, com a devolução")]
    public async Task Propostas_VoltamComOsAtosDaBanca()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        JulgamentoDeRecurso julgamento = await LerAsync(cenario, "julgamento");

        PropostaDoJulgamento votada = julgamento.PropostaAtual!;
        votada.ItemMelhora.Should().BeTrue();
        votada.Notas.Should().ContainSingle().Which.AreaCodigo.Should().Be("MATEMATICA");
        votada.Votos.Should().ContainSingle().Which.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        (votada.Votacao!.SentidoApurado, votada.Votacao.Favoraveis, votada.Votacao.Desfavoraveis, votada.Votacao.Ausentes)
            .Should().Be((SentidoDoMotivo.Favoravel, 1, 0, 2));
        julgamento.Propostas.Single(proposta => proposta.Numero == 1).Devolucao!.Justificativa.ParaBytes().Should().Equal(1);
    }

    [Fact(DisplayName = "O julgamento seguinte volta ligado ao anterior e sem decisão")]
    public async Task JulgamentoSeguinte_VoltaLigadoAoAnterior()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        JulgamentoDeRecurso seguinte = await LerAsync(cenario, "seguinte");

        (seguinte.AnteriorId, seguinte.Decisao).Should().Be((cenario.Identificadores["julgamento"], null));
    }

    private static async Task<JulgamentoDeRecurso> LerAsync(CenarioDoJulgamentoGravado cenario, string nome)
    {
        Guid id = cenario.Identificadores[nome];
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return await contexto.JulgamentosDeRecurso.AsNoTracking().AsSplitQuery()
            .Include(julgamento => julgamento.Recursos)
            .Include(julgamento => julgamento.Encaminhamentos)
            .Include(julgamento => julgamento.Propostas).ThenInclude(proposta => proposta.Notas)
            .Include(julgamento => julgamento.Propostas).ThenInclude(proposta => proposta.Votos)
            .Include(julgamento => julgamento.Propostas).ThenInclude(proposta => proposta.Votacao)
            .Include(julgamento => julgamento.Propostas).ThenInclude(proposta => proposta.Devolucao)
            .Include(julgamento => julgamento.Decisao)
            .SingleAsync(julgamento => julgamento.Id == id);
    }
}
