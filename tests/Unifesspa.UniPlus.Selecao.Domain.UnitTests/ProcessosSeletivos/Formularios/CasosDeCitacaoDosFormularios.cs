namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

internal static class CasosDeCitacaoDosFormularios
{
    internal static FormularioProcesso Formulario() => LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);

    internal static ColetaDoFormulario Coleta(params ItemDoGrafo[] itens) => new ColetaDoFormulario(
        new(CodigoDoFormulario.Criar("INSCRICAO").Value!, null, true), itens, [], [], []).ComAsRegrasDoGrafo();

    internal static ItemDoGrafo Item(string codigo, int ordem, params string[] citados) => new(codigo, ordem, null, citados);

    internal static PosicoesEnviadas Posicoes(params string[] itens) => new(itens, [], new Dictionary<string, IReadOnlyList<string>>(), [], []);

    internal static CatalogoDosDadosCitados Catalogo() => new(
        new Dictionary<string, string> { ["POSTERIOR"] = "HABILITACAO", ["DECLARADO"] = "HABILITACAO" },
        ["DECLARADO"], new Dictionary<string, IReadOnlyCollection<string>> { ["DERIVADO"] = ["AUSENTE"] })
    { DadosDeIntegracao = ["INTEGRACAO"] };

    internal static ConhecimentoDosDados Conhecimento(ColetaDoFormulario coleta, params ColetaDoFormulario[] outros) =>
        new([coleta, .. outros], Catalogo(), []);

    internal static ColetaDoFormulario Outro(string codigo, bool obrigatorio, string dado) => new(
        new(CodigoDoFormulario.Criar(codigo).Value!, null, obrigatorio), [Item(dado, 0)], [], [], []);
}
