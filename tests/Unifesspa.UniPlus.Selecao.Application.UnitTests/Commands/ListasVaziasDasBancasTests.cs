namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListasVaziasDasBancasTests
{
    [Fact]
    public void Conferir_ListaGravada_AceitaMasCadastroNovoRecusa()
    {
        ContextoDoCatalogo catalogo = Catalogo();
        ProcessoSeletivo processo = Processo();
        ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo, catalogo.ComListasJaGravadas(ListasVaziasJaGravadas.Todas)).Should().BeEmpty();
        ItemDeConferenciaInput item = new("item", "Texto", [[new CondicaoPrecondicaoInput("COR", "ALGUM_DE", JsonSerializer.SerializeToElement(Array.Empty<string>()))]]);
        ConferenciaDasCondicoesDosItensDaBanca.Conferir([item], "banca", catalogo)
            .Should().ContainSingle().Which.Error.Message.Should().Contain("Informe ao menos um valor.");
    }

    private static ContextoDoCatalogo Catalogo() => new(
        new Dictionary<string, DadoCandidatoView>(), new Dictionary<string, DadoDoCatalogo>(),
        new Dictionary<string, DescritorDadoCandidato> { ["COR"] = DescritorDadoCandidato.Criar("COR", TipoDominioDado.CategoricoEstatico, ["PRETA"]).Value! },
        new Dictionary<string, DominioDeValores>());

    private static ProcessoSeletivo Processo()
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("analise").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), [], BancasDeTeste.Regra());
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Bancas", [banca], out _);
        CondicaoDnf condicao = CondicaoDnf.Criar("COR", Operador.AlgumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        processo.IdentidadesDasBancas.Single(identidade => identidade.Id == banca.Id).ConciliarDeclaracao(
            new(banca.Chave, null, [ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Verificar", 1, predicado)]));
        return processo;
    }
}
