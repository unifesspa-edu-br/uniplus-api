namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Trait("Category", "Integration")]
public sealed class PareceresDaClassificacaoRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Instante = new(2026, 1, 10, 14, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Devolve só o parecer que nenhum outro substituiu, com os itens na ordem e a situação da pessoa no cálculo dele")]
    public async Task ObterVigentes_ComSubstituicao_DevolveOUltimo()
    {
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext);
        Guid[] pessoas = await c.InscreverAsync(6);
        CalculoDaClassificacao calculo = await c.CalcularAsync(pessoas);
        Guid eliminada = pessoas[CenarioDoParecerSobreOCalculo.Eliminada];
        ParecerDaClassificacao primeiro = await c.DarParecerAsync(calculo, eliminada, Instante);
        ParecerDaClassificacao segundo = await c.DarParecerAsync(calculo, eliminada, Instante.AddHours(1), primeiro.Id, ["9.2", "3.8"], [1, 2, 3]);

        ParecerVigenteDaClassificacao vigente = (await ObterAsync(c, 1, [eliminada, pessoas[0]])).Should().ContainSingle().Which.Value;

        vigente.Parecer.Id.Should().Be(segundo.Id);
        vigente.Parecer.TextoComplementar!.ParaBytes().Should().Equal(1, 2, 3);
        vigente.Parecer.ItensDescumpridos.OrderBy(static item => item.Ordem).Select(static item => item.Item).Should().Equal("9.2", "3.8");
        (vigente.Avaliada.CalculoId, vigente.Avaliada.InscricaoId, vigente.Avaliada.Sentido).Should().Be((calculo.Id, eliminada, SentidoDoMotivo.Desfavoravel));
    }

    [Fact(DisplayName = "O parecer de um cálculo anterior continua vigente até ser substituído, mas não o de outro ciclo nem o de quem não foi pedido")]
    public async Task ObterVigentes_OutroCalculoCicloOuPessoa_SoOMesmoCicloEPessoa()
    {
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext);
        Guid[] pessoas = await c.InscreverAsync(6);
        CalculoDaClassificacao primeiro = await c.CalcularAsync(pessoas);
        await c.DarParecerAsync(primeiro, pessoas[0], Instante);
        await c.DarParecerAsync(primeiro, pessoas[1], Instante);
        await c.CalcularAsync(pessoas);

        (await ObterAsync(c, 1, [pessoas[0]])).Should().ContainSingle().Which.Value.Avaliada.CalculoId.Should().Be(primeiro.Id);
        (await ObterAsync(c, 2, [pessoas[0]])).Should().BeEmpty();
    }

    [Fact(DisplayName = "O parecer faz a avaliação da etapa contar como iniciada só a partir do início dela")]
    public async Task ListarAvaliacoesIniciadas_ParecerAntesEDepoisDoInicio_ContaSoODepois()
    {
        DateTimeOffset inicio = Instante.AddDays(5);
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext, inicio);
        Guid[] pessoas = await c.InscreverAsync(6);
        CalculoDaClassificacao calculo = await c.CalcularAsync(pessoas);
        FonteDaAvaliacaoDaClassificacao fonte = new(c.Contexto);
        await c.DarParecerAsync(calculo, pessoas[0], Instante);
        (await fonte.ListarAsync(c.ProcessoId)).Should().BeEmpty();

        await c.DarParecerAsync(calculo, pessoas[1], inicio.AddHours(1));

        (await fonte.ListarAsync(c.ProcessoId)).Should().Equal(new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaEtapa(c.EtapaId), inicio.AddHours(1)));
        (await fonte.ListarAsync(Guid.NewGuid())).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca com parecer dado aparece entre as que já praticaram atos, só no processo dela")]
    public async Task LerAtosDasBancas_BancaComParecer_Conta()
    {
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext);
        Guid[] pessoas = await c.InscreverAsync(6);
        await c.DarParecerAsync(await c.CalcularAsync(pessoas), pessoas[0], Instante);
        AtosPraticadosPelasBancas atos = new(c.Contexto);

        (await atos.LerAsync(c.ProcessoId, [c.BancaId, Guid.NewGuid()], default)).ComParecerDaClassificacao.Should().Equal(c.BancaId);
        (await atos.LerAsync(Guid.NewGuid(), [c.BancaId], default)).ComParecerDaClassificacao.Should().BeEmpty();
    }

    private static Task<IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao>> ObterAsync(CenarioDoParecerSobreOCalculo c, int ciclo, Guid[] inscricoes) =>
        new PareceresDaClassificacaoRepository(c.Contexto).ObterVigentesAsync(OcorrenciaDoItemDoEdital.Criar(c.ProcessoId, c.Item, ciclo), inscricoes);
}
