namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListaVaziaDoItemNaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConferirCopias_ListaDoItem_ExigeParNaVersaoVigente(bool gravada)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Condições", out _);
        DadoColetado cor = DadoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        DadoColetado item = DadoColetadoDeTeste.Coletando("TEM_RENDA", 100).ExibidoQuando(Predicado()).Construir();
        processo.DefinirItens(gravada ? [cor, item] : [cor]).IsSuccess.Should().BeTrue();
        ListasVaziasJaGravadas listas = ListasVaziasDaVersaoPublicada.De(ConfiguracaoPublicadaDeTeste.DoProcesso(processo));
        processo.DefinirItens([cor, item]).IsSuccess.Should().BeTrue();
        DadoCandidatoView dado = CatalogoDoConjuntoBasico.Dados.Single(static d => d.Codigo == "DESEJA_NOME_SOCIAL") with { Codigo = "TEM_RENDA" };
        Result<CopiasConferidas> resultado = ReconferenciaDasCopiasDoItem.Conferir(processo, CatalogoDoConjuntoBasico.Com([dado]), null, listas: listas);
        if (gravada) resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        else resultado.Errors.Should().Contain(e => e.Error.Message.Contains("Informe ao menos um valor.", StringComparison.Ordinal));
    }

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("COR_RACA", Operador.AlgumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;
}
