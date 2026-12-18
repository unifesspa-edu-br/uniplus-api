namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListasVaziasDasBancasNaRetificacaoTests
{
    [Theory]
    [InlineData(false, "COR", Operador.AlgumDe, false)]
    [InlineData(true, "COR", Operador.AlgumDe, true)]
    [InlineData(true, "COR", Operador.NenhumDe, false)]
    [InlineData(true, "SEXO", Operador.AlgumDe, false)]
    public void Conferir_CondicaoDaBanca_ExigeParGravado(bool gravada, string dado, Operador operador, bool aceita)
    {
        ProcessoSeletivo processo = Processo();
        if (gravada) DefinirCondicao(processo, "COR", Operador.AlgumDe);
        ListasVaziasJaGravadas listas = ListasVaziasDaVersaoPublicada.De(ConfiguracaoPublicadaDeTeste.DoProcesso(processo));
        DefinirCondicao(processo, dado, operador);
        FieldError[] erros = ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo, Catalogo().ComListasJaGravadas(listas));
        if (aceita) erros.Should().BeEmpty();
        else erros.Should().ContainSingle().Which.Error.Message.Should().Contain("Informe ao menos um valor.");
    }

    private static ContextoDoCatalogo Catalogo() => new(
        new Dictionary<string, DadoCandidatoView>(), new Dictionary<string, DadoDoCatalogo>(),
        new Dictionary<string, DescritorDadoCandidato>
        {
            ["COR"] = DescritorDadoCandidato.Criar("COR", TipoDominioDado.CategoricoEstatico, ["PRETA"]).Value!,
            ["SEXO"] = DescritorDadoCandidato.Criar("SEXO", TipoDominioDado.CategoricoEstatico, ["F"]).Value!
        },
        new Dictionary<string, DominioDeValores>());

    private static ProcessoSeletivo Processo()
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("analise").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), [], BancasDeTeste.Regra());
        return ProcessoSeletivoConformeBuilder.Criar("PS Bancas", [banca], out _);
    }

    private static void DefinirCondicao(ProcessoSeletivo processo, string dado, Operador operador)
    {
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(i => i.Chave.Valor == "analise");
        CondicaoDnf condicao = CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Verificar", 1, predicado)]));
    }
}
