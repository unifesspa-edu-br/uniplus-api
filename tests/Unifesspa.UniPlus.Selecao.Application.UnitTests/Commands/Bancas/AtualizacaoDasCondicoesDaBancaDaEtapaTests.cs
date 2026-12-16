namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class AtualizacaoDasCondicoesDaBancaDaEtapaTests
{
    private static readonly TipoBancaView Tipo = new(Guid.NewGuid(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []);

    [Fact]
    public async Task DefinirEtapas_AlteraCondicoes_MantemIdentidadeDoItem()
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");
        ProcessoSeletivo processo = ProcessoComAEtapa(etapa);
        DefinicaoDasEtapas definicao = Definicao(processo);
        (await Definir(definicao, processo, etapa.Id, null, null)).IsSuccess.Should().BeTrue();
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single();
        ItemDeConferencia item = identidade.ItensDeConferencia.Single();
        foreach (IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? condicoes in Sequencia())
        {
            (await Definir(definicao, processo, etapa.Id, identidade.Id, condicoes)).IsSuccess.Should().BeTrue();
            identidade.ItensDeConferencia.Single().Id.Should().Be(item.Id);
            (item.Predicado?.Clausulas.Count).Should().Be(condicoes?.Count);
        }
    }

    [Fact]
    public async Task DefinirEtapas_AcumulaFormaESemantica()
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");
        ProcessoSeletivo processo = ProcessoComAEtapa(etapa);
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?> condicoes =
            [[new("renda", "INVALIDO", JsonSerializer.SerializeToElement(1)), new("DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement(1))]];
        Result resultado = await Definir(Definicao(processo), processo, etapa.Id, null, condicoes);
        resultado.Errors.Select(static erro => erro.Field).Should()
            .Contain("etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][0].operador")
            .And.Contain("etapas[0].bancas[0].itensDeConferencia[0].condicoes[0][1].dado");
    }

    private static IReadOnlyList<IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>?> Sequencia() =>
        [[[new("renda", "IGUAL", JsonSerializer.SerializeToElement(1))]], null];

    private static DefinicaoDasEtapas Definicao(ProcessoSeletivo processo)
    {
        ITipoBancaReader leitor = Substitute.For<ITipoBancaReader>();
        leitor.ObterPorIdAsync(Tipo.Id, Arg.Any<CancellationToken>()).Returns(Tipo);
        IDadoCandidatoReader dados = Substitute.For<IDadoCandidatoReader>();
        dados.ListarAsync(Arg.Any<CancellationToken>()).Returns([CatalogoDasBancasDeTeste.Renda()]);
        return new CadastrosDeApoioDeDefinirEtapas(TiposDeBanca: leitor, Modalidades: CadastrosVivos.Modalidades()) { Dados = dados }.Definicao(ReaderPadrao(), RepositorioCom(processo));
    }

    private static Task<Result> Definir(DefinicaoDasEtapas definicao, ProcessoSeletivo processo, Guid etapa, Guid? banca,
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? condicoes)
    {
        BancaDaEtapaInput declaracao = new(Tipo.Id, Id: banca) { ModalidadesDaConvocacao = ["AC"], ItensDeConferencia = [new("a", "Texto", condicoes)] };
        EtapaProcessoInput entrada = EtapaInput("Prova", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1, etapa) with { Bancas = [declaracao] };
        return definicao.DefinirAsync(processo, new(processo.Id, [entrada]), new DateOnly(2026, 1, 1), CancellationToken.None);
    }
}
