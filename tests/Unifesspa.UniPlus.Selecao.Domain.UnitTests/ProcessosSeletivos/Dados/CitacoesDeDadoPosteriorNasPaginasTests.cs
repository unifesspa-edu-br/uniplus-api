namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CitacoesDeDadoPosteriorNasPaginasTests
{
    [Fact]
    public void DefinirFormulario_DuasPaginasCitamMesmoDadoPosterior_RecusaCadaPagina()
    {
        const string dado = "MODALIDADE_CONVOCACAO";
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        PredicadoDnf exibicao = ExibicaoDeTeste.Quando(dado, Operador.Igual, "AC");
        PaginaDoFormulario[] paginas = [Pagina("PRIMEIRA", 0, exibicao), Pagina("SEGUNDA", 1, exibicao), FormularioDeTeste.Paginas()[^1]];
        FormularioDeclarado declarado = FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, cenario.FaseDaInscricao.Id);
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { [dado] = "HABILITACAO" }, [], new Dictionary<string, IReadOnlyCollection<string>>()) { DadosCalculados = [dado] };

        Result resultado = cenario.Processo.DefinirFormulario(declarado, null, paginas, null, new(null, null), catalogo);

        resultado.Errors.Where(static erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior)
            .Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
                ("paginas[0].exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior),
                ("paginas[1].exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    private static PaginaDoFormulario Pagina(string codigo, int ordem, PredicadoDnf exibicao) =>
        PaginaDoFormulario.Criar(new PaginaEstrutura(codigo, ordem, TipoPaginaFormulario.Secao, null), codigo, null, null, exibicao).Value!;
}
