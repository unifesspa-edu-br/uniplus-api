namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

public sealed class PrimeirosEnviosDaConvocacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarPrimeirosEnvios_ReenvioEOutraConvocacao_DevolveSomentePrimeirosDaPedida()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        DateTimeOffset instante = CenarioDeDesignacaoParaAutorizacao.Inicio;
        await GravarAsync(cenario, convocacao, instante);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<PrimeiroEnvioDaConvocacao> lidos = await new EncaminhamentosDaConvocacaoRepository(contexto)
            .ListarPrimeirosEnviosAsync([convocacao.Id], CancellationToken.None);
        PrimeiroEnvioDaConvocacao[] esperados = [new(convocacao.Id, "UM", instante), new(convocacao.Id, "DOIS", instante.AddMinutes(1))];
        lidos.Should().BeEquivalentTo(esperados);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    private static async Task GravarAsync(CenarioDeDesignacaoParaAutorizacao cenario, ConvocacaoDaChamada convocacao, DateTimeOffset instante)
    {
        Incluir(cenario, convocacao, "UM", instante.AddMinutes(2));
        Incluir(cenario, convocacao, "UM", instante);
        Incluir(cenario, convocacao, "DOIS", instante.AddMinutes(1));
        Incluir(cenario, convocacao with { Id = Guid.CreateVersion7() }, "UM", instante);
        await cenario.Contexto.SaveChangesAsync();
    }

    private static void Incluir(CenarioDeDesignacaoParaAutorizacao cenario, ConvocacaoDaChamada pessoa, string formulario, DateTimeOffset instante)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            CenarioDaInscricaoGravada.Respostas(), CenarioDaInscricaoGravada.SemGrupos(), []);
        ConvocacaoDoComprovante convocacao = new(pessoa.Id, formulario, cenario.VersaoId, new("AC", "Ampla concorrência"), null);
        cenario.Contexto.ComprovantesInscricao.Add(ComprovanteInscricao.EmitirDaConvocacao(pessoa.InscricaoId, "000123", instante,
            preenchimento, new Dictionary<string, JsonElement>(), [], convocacao));
    }
}
