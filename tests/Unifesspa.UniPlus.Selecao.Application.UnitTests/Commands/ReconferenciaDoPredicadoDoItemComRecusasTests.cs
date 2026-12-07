namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ReconferenciaDoPredicadoDoItemComRecusasTests
{
    [Fact]
    public void Aplicar_DuasCondicoesComValoresRemovidos_DevolveTodasNasPosicoes()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        DadoColetado item = DadoColetadoDeTeste.Coletando("TEM_RENDA", 100).ComRotulo("Tem renda?").ComObrigatoriedade(Obrigatoriedade.Quando(Predicado())).Construir();
        processo.DefinirItens([item]).IsSuccess.Should().BeTrue();
        IReadOnlyList<DadoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Com([CatalogoDoConjuntoBasico.Dados.Single(static dado => dado.Codigo == "DESEJA_NOME_SOCIAL") with
        { Codigo = "TEM_RENDA", Nome = "Tem renda?", Binding = "CAMPO_FORMULARIO:TEM_RENDA" }]).Select(SemValores)];

        int indice = FormularioDeTeste.IndiceDoItemDaInscricao(processo, "TEM_RENDA");
        Result resposta = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"formularios[0].itens[{indice}].predicadoObrigatoriedade[0][0].valor", "PredicadoDnf.ValorForaDoDominio"),
            ($"formularios[0].itens[{indice}].predicadoObrigatoriedade[1][1].valor", "PredicadoDnf.ValorForaDoDominio"));
    }

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, Condicao("PRETA")), (1, Condicao("PARDA")), (1, Condicao("BRANCA"))]).Value!;

    private static CondicaoDnf Condicao(string valor) => CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;

    private static DadoCandidatoView SemValores(DadoCandidatoView dado) => dado.Codigo != "COR_RACA" ? dado : dado with
    {
        ValoresDominio = [.. dado.ValoresDominio!.Where(static valor => valor is not ("PRETA" or "BRANCA"))],
        ValoresDominioDeclarados = [.. dado.ValoresDominioDeclarados!.Where(static valor => valor.Codigo is not ("PRETA" or "BRANCA"))],
    };
}
