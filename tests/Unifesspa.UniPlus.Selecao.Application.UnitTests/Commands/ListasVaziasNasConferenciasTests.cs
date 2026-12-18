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

public sealed class ListasVaziasNasConferenciasTests
{
    private static PredicadoDnf Vazio() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("COR_RACA", Operador.AlgumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;

    private static ProcessoSeletivo Processo() => ProcessoSeletivoConformeBuilder.Criar("PS Condições", out _);

    private static ContextoDoCatalogo Contexto(ProcessoSeletivo processo) => ContextoDoCatalogo.De(processo, CatalogoDoConjuntoBasico.Dados);

    [Fact]
    public void DoItemGravado_ListaVazia_AceitaMasRecusaNaEscritaNova()
    {
        ProcessoSeletivo processo = Processo();
        ContextoDoCatalogo contexto = Contexto(processo);
        DadoCandidatoView dado = CatalogoDoConjuntoBasico.Dados.Single(static d => d.Codigo == "DESEJA_NOME_SOCIAL");
        DadoColetado item = DadoColetadoDeTeste.Coletando("DESEJA_NOME_SOCIAL", 0).ExibidoQuando(Vazio()).Construir();
        ConferenciaDoItemNoCatalogo.DoItemGravado(item, dado, false, contexto.ComListasJaGravadas(ListasVaziasJaGravadas.Todas)).Should().BeEmpty();
        ConferenciaDoItemNoCatalogo.Semantica(dado, item.TipoDeCampo, RegrasLidasDoCampo.De(item.Regras), contexto)
            .Should().ContainSingle().Which.Error.Message.Should().Be("Informe ao menos um valor.");
    }

    [Fact]
    public void DoGrupoGravado_ListaVazia_AceitaMasRecusaNaEscritaNova()
    {
        ContextoDoCatalogo contexto = Contexto(Processo());
        ExibicaoEObrigatoriedade regras = new(Vazio(), Obrigatoriedade.Nunca);
        ConferenciaDoItemNoCatalogo.DoGrupoGravado(regras, contexto.ComListasJaGravadas(ListasVaziasJaGravadas.Todas)).Should().BeEmpty();
        ConferenciaDoItemNoCatalogo.DoGrupo(regras.Exibicao, null, contexto)
            .Should().ContainSingle().Which.Error.Message.Should().Be("Informe ao menos um valor.");
    }

    [Fact]
    public void ConferirCopias_ItemComListaVazia_AceitaMasEscritaNovaRecusa()
    {
        ProcessoSeletivo processo = Processo();
        DadoColetado item = DadoColetadoDeTeste.Coletando("TEM_RENDA", 100).ExibidoQuando(Vazio()).Construir();
        DadoColetado cor = DadoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        Result definido = processo.DefinirItens([cor, item]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
        DadoCandidatoView dado = CatalogoDoConjuntoBasico.Dados.Single(static d => d.Codigo == "DESEJA_NOME_SOCIAL") with { Codigo = "TEM_RENDA" };
        ReconferenciaDasCopiasDoItem.Conferir(processo, CatalogoDoConjuntoBasico.Com([dado]), null, listas: ListasVaziasJaGravadas.Todas).IsSuccess.Should().BeTrue();
        ConferenciaDoItemNoCatalogo.SemanticaDoPredicado("exibicao", Vazio(), Contexto(processo))
            .Should().ContainSingle().Which.Error.Message.Should().Be("Informe ao menos um valor.");
    }
}
