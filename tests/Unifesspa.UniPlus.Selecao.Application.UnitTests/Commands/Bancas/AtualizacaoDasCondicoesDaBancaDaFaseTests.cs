namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class AtualizacaoDasCondicoesDaBancaDaFaseTests
{
    private static readonly TipoBancaView Tipo = new(Guid.NewGuid(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []);

    [Fact]
    public async Task DefinirFases_AlteraCondicoes_MantemIdentidadeDoItem()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        cenario.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns([CatalogoDasBancasDeTeste.Renda()]);
        cenario.Relogio = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        cenario.TipoBancaReader.ObterPorIdAsync(Tipo.Id, Arg.Any<CancellationToken>()).Returns(Tipo);
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());
        (await cenario.DefinirFasesAsync(fase with { BancasRequeridas = [Banca(null, null)] })).IsSuccess.Should().BeTrue();
        IdentidadeDaBanca identidade = cenario.Processo.IdentidadesDasBancas.Single();
        ItemDeConferencia item = identidade.ItensDeConferencia.Single();
        foreach (IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? condicoes in Sequencia())
        {
            (await cenario.DefinirFasesAsync(fase with { BancasRequeridas = [Banca(identidade.Id, condicoes)] })).IsSuccess.Should().BeTrue();
            identidade.ItensDeConferencia.Single().Id.Should().Be(item.Id);
            (item.Predicado?.Clausulas.Count).Should().Be(condicoes?.Count);
        }
    }

    [Fact]
    public async Task DefinirFases_AcumulaTipoFormaESemantica()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        cenario.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns([CatalogoDasBancasDeTeste.Renda()]);
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());
        BancaRequeridaInput banca = Banca(null, [[new("DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement(1))]]) with
        { ItensDeConferencia = [new("INVALIDA", "Texto", [[new("DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement(1))]])] };
        Result resultado = await cenario.DefinirFasesAsync(fase with { BancasRequeridas = [banca] });
        resultado.Errors.Select(static erro => erro.Field).Should().Contain("fases[0].bancasRequeridas[0].tipoBancaId")
            .And.Contain("fases[0].bancasRequeridas[0].itensDeConferencia[0].chave")
            .And.Contain("fases[0].bancasRequeridas[0].itensDeConferencia[0].condicoes[0][0].dado");
    }

    private static IReadOnlyList<IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>?> Sequencia() =>
        [[[new("renda", "IGUAL", JsonSerializer.SerializeToElement(1))]], null];

    private static BancaRequeridaInput Banca(Guid? id, IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? condicoes) =>
        new(Tipo.Id, [], null, id) { ModalidadesDaConvocacao = ["AC"], ItensDeConferencia = [new("a", "Texto", condicoes)] };
}
