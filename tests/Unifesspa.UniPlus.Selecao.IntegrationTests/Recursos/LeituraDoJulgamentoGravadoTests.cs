namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>As oito tabelas voltam ao julgamento com as partes nos lugares certos.</summary>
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
        julgamento.Decisao!.ResultadoCifrado.Should().Equal(1);
        julgamento.Decisao.Justificativa.ParaBytes().Should().Equal(1);
    }

    [Fact(DisplayName = "A proposta votada volta com o voto e a contagem, e a devolvida, com a devolução")]
    public async Task Propostas_VoltamComOsAtosDaBanca()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        JulgamentoDeRecurso julgamento = await LerAsync(cenario, "julgamento");

        PropostaDoJulgamento votada = julgamento.PropostaAtual!;
        votada.ResultadoCifrado.Should().Equal(1);
        votada.Votos.Should().ContainSingle().Which.ResultadoCifrado.Should().Equal(1);
        votada.Votacao!.ResultadoCifrado.Should().Equal(1);
        votada.Votacao.Ausentes.Should().Be(2);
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
            .Include(julgamento => julgamento.Propostas).ThenInclude(proposta => proposta.Votos)
            .Include(julgamento => julgamento.Propostas).ThenInclude(proposta => proposta.Votacao)
            .Include(julgamento => julgamento.Propostas).ThenInclude(proposta => proposta.Devolucao)
            .Include(julgamento => julgamento.Decisao)
            .SingleAsync(julgamento => julgamento.Id == id);
    }
}
