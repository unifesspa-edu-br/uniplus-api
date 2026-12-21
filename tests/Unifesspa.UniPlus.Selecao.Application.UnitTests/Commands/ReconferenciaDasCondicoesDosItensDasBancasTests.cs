namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ReconferenciaDasCondicoesDosItensDasBancasTests
{
    private static ProcessoSeletivo Processo(PredicadoDnf? predicado)
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("analise").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), [], BancasDeTeste.Regra());
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Reconferência", [banca], out _);
        processo.IdentidadesDasBancas.Single(identidade => identidade.Id == banca.Id).ConciliarDeclaracao(
            new(banca.Chave, null, [ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Verificar", 1, predicado)]));
        return processo;
    }

    private static PredicadoDnf Predicado(string dado, Operador operador, object valor) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    private static CatalogoVivo Catalogo(IEnumerable<DadoCandidatoView> dados)
    {
        DadoCandidatoView[] lista = [.. dados];
        return new(lista, lista.ToDictionary(static dado => dado.Codigo, StringComparer.Ordinal), DadosDeModalidadeDeTeste.DoCatalogo,
            new Dictionary<string, string>(), new Dictionary<Guid, TipoDocumentoView>(), [], new Dictionary<Guid, string>());
    }

    [Fact]
    public void DadoDesativado_RecusaNoCampoDoItem()
    {
        DadoCandidatoView dado = CatalogoDoConjuntoBasico.Dados.First(static dado => dado.DominioValor == TipoDoDado.SimOuNao);
        ProcessoSeletivo processo = Processo(Predicado(dado.Codigo, Operador.Igual, true));
        CatalogoVivo catalogo = Catalogo([dado with { Ativo = false }]);
        FieldError recusa = ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo, ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(processo, catalogo, ListasVaziasJaGravadas.Todas)).Should().ContainSingle().Which;
        recusa.Field.Should().Be("fases[0].bancasRequeridas[0].itensDeConferencia[0].condicoes[0][0].dado");
        recusa.Error.Code.Should().Be("PredicadoDnf.DadoDesconhecido");
    }

    [Fact]
    public void CondicaoDoSegundoItem_EntidadeForaDeOrdem_RecusaNaPosicaoDeclarada()
    {
        ProcessoSeletivo processo = Processo(null);
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(banca => banca.Chave.Valor == "analise");
        IdentidadesDasBancasDeTeste.PrepararItensForaDeOrdem(identidade);
        ItemDeConferencia condicional = ItemDeConferencia.Criar(ChaveLocal.Criar("b").Value, "Texto", 2, Predicado("AUSENTE", Operador.Igual, true));
        identidade.ItensDeConferencia.Single(item => item.Chave.Valor == "b").Assumir(condicional);
        CatalogoVivo catalogo = Catalogo([]);
        FieldError recusa = ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo,
            ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(processo, catalogo, ListasVaziasJaGravadas.Todas)).Should().ContainSingle().Which;
        recusa.Field.Should().Be("fases[0].bancasRequeridas[0].itensDeConferencia[1].condicoes[0][0].dado");
    }

    [Theory]
    [InlineData(Operador.Igual, "OUTRA", "PredicadoDnf.ValorForaDoDominio")]
    [InlineData(Operador.MaiorIgual, "1", "PredicadoDnf.OperadorIncompativelComDominio")]
    public void DominioAlterado_Recusa(Operador operador, string valor, string codigo)
    {
        ProcessoSeletivo processo = Processo(Predicado("COR", operador, operador == Operador.MaiorIgual ? 1 : valor));
        ContextoDoCatalogo catalogo = new(new Dictionary<string, DadoCandidatoView>(), new Dictionary<string, Unifesspa.UniPlus.Regras.Formularios.DadoDoCatalogo>(),
            new Dictionary<string, DescritorDadoCandidato> { ["COR"] = DescritorDadoCandidato.Criar("COR", TipoDominioDado.CategoricoEstatico, ["PRETA"]).Value! }, new Dictionary<string, DominioDeValores>());
        ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo, catalogo).Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
    }

    [Fact]
    public void ValorDesativado_RecusaNoValorDaCondicao()
    {
        DadoCandidatoView dado = CatalogoDoConjuntoBasico.Dados.Single(static dado => dado.Codigo == "COR_RACA");
        DadoValorDominioViewItem[] valores = [.. dado.ValoresDominioDeclarados!.Select(static valor =>
            valor.Codigo == "PRETA" ? valor with { Ativo = false } : valor)];
        ProcessoSeletivo processo = Processo(Predicado("COR_RACA", Operador.Igual, "PRETA"));
        CatalogoVivo catalogo = Catalogo([dado with { ValoresDominioDeclarados = valores }]);
        FieldError recusa = ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo, ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(processo, catalogo, ListasVaziasJaGravadas.Todas)).Should().ContainSingle().Which;
        recusa.Field.Should().EndWith(".condicoes[0][0].valor");
        recusa.Error.Code.Should().Be("PredicadoDnf.ValorForaDoDominio");
    }

    [Fact]
    public void SemCondicoesOuComListaVazia_NaoRecusa()
    {
        ProcessoSeletivo semCondicoes = Processo(null);
        ProcessoSeletivo vazio = Processo(PredicadoDnf.SemClausula);
        CatalogoVivo catalogo = Catalogo([]);
        ReconferenciaDasCondicoesDosItensDasBancas.Conferir(semCondicoes, ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(semCondicoes, catalogo, ListasVaziasJaGravadas.Todas)).Should().BeEmpty();
        ReconferenciaDasCondicoesDosItensDasBancas.Conferir(vazio, ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(vazio, catalogo, ListasVaziasJaGravadas.Todas)).Should().BeEmpty();
    }

    [Fact]
    public void CondicaoValida_NaoRecusa()
    {
        DadoCandidatoView dado = CatalogoDoConjuntoBasico.Dados.First(static dado => dado.DominioValor == TipoDoDado.SimOuNao);
        ProcessoSeletivo processo = Processo(Predicado(dado.Codigo, Operador.Igual, true));
        ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo, ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(processo, Catalogo([dado]), ListasVaziasJaGravadas.Todas)).Should().BeEmpty();
    }

    [Fact]
    public async Task CondicaoDesconhecidaEUnidadeExcluida_RecusamJuntas()
    {
        ProcessoSeletivo processo = Processo(Predicado("AUSENTE", Operador.Igual, true));
        RecopiaAoCongelar servico = new ServicosDoCongelamentoDeTeste().ComUnidades(ResolvedorDeUnidadeDeTeste.Com()).Recopia();
        Result<RecopiadoAoCongelar> resultado = await servico.RecopiarAsync(processo, Catalogo(CatalogoDoConjuntoBasico.Dados),
            new PrimeiraPublicacao(), MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(static erro => erro.Error.Code).Should().ContainInOrder("FaseCronograma.UnidadeResponsavelNaoEncontrada", "PredicadoDnf.DadoDesconhecido");
    }
}
