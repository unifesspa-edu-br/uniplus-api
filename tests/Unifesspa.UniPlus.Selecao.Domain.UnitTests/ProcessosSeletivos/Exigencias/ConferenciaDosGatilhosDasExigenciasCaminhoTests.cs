namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cada ocorrência de dado desconhecido na condição de aplicação de uma exigência é recusada uma vez, no campo
/// <c>documentosExigidos.exigencias[e].condicoes[c][k].codigoDoDado</c>: <c>e</c> é a posição da exigência, <c>c</c> a alternativa e <c>k</c> a
/// condição dentro dela.
/// </summary>
public sealed class ConferenciaDosGatilhosDasExigenciasCaminhoTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private const string Conhecido = "origem_escolar";
    private const string Desconhecido = "dado_desconhecido";

    private readonly FaseCronograma _inscricao = FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true);
    private readonly FaseCronograma _habilitacao = FaseDeTeste.Criar(5, "HABILITACAO");

    private ConhecimentoDosDados Conhecimento(FormularioDeclarado inscricao) =>
        new([ColetaDeTeste.Coleta(inscricao, Conhecido)], CadastrosDeTeste.SemDadosNoCatalogo, [_inscricao, _habilitacao]);

    private GatilhoDaExigencia Gatilho(FormularioDeclarado formulario, int posicao, params string[][] alternativas) =>
        new(posicao, formulario.Codigo, _inscricao.Id, [.. alternativas.SelectMany(static (dados, alternativa) => dados.Select(dado => Condicao(alternativa, dado)))]);

    private static CondicaoGatilho Condicao(int alternativa, string dado) =>
        CondicaoGatilho.Criar(alternativa, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;

    private string[] Campos(params string[][] exigencias)
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        return [.. ConferenciaDosGatilhosDasExigencias.Conferir(
                Conhecimento(inscricao), [.. exigencias.Select((dados, posicao) => Gatilho(inscricao, posicao, dados))], NenhumDado)
            .Select(static recusa => recusa.Field!)];
    }

    [Fact(DisplayName = "A recusa aponta a exigência, a alternativa e a condição do dado")]
    public void Recusa_ApontaExigenciaAlternativaECondicao()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);

        IReadOnlyList<FieldError> recusas = ConferenciaDosGatilhosDasExigencias.Conferir(
            Conhecimento(inscricao), [Gatilho(inscricao, 0, [Conhecido], [Conhecido, Desconhecido])], NenhumDado);

        recusas.Should().ContainSingle().Which.Field.Should().Be("documentosExigidos.exigencias[0].condicoes[1][1].codigoDoDado");
    }

    [Fact(DisplayName = "A primeira condição da primeira alternativa da primeira exigência é o caminho [0][0][0]")]
    public void Recusa_NaPrimeiraCondicao_UsaAPosicaoZero()
    {
        Campos([Desconhecido]).Should().Equal("documentosExigidos.exigencias[0].condicoes[0][0].codigoDoDado");
    }

    [Fact(DisplayName = "O mesmo dado em duas condições recebe duas recusas")]
    public void MesmoDadoEmDuasCondicoes_DuasRecusas()
    {
        Campos([Desconhecido, Desconhecido]).Should().Equal(
            "documentosExigidos.exigencias[0].condicoes[0][0].codigoDoDado", "documentosExigidos.exigencias[0].condicoes[0][1].codigoDoDado");
    }

    [Fact(DisplayName = "Três exigências recusadas saem na ordem da exigência, da alternativa e da condição")]
    public void TresExigenciasRecusadas_SaemEmOrdem()
    {
        Campos([Desconhecido], [Conhecido], [Conhecido, Desconhecido], [Desconhecido]).Should().Equal(
            "documentosExigidos.exigencias[0].condicoes[0][0].codigoDoDado",
            "documentosExigidos.exigencias[2].condicoes[0][1].codigoDoDado",
            "documentosExigidos.exigencias[3].condicoes[0][0].codigoDoDado");
    }

    [Fact(DisplayName = "A exigência sem condição mantém a posição das seguintes")]
    public void ExigenciaSemCondicao_MantemOIndiceDasSeguintes()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);

        IReadOnlyList<FieldError> recusas = ConferenciaDosGatilhosDasExigencias.Conferir(
            Conhecimento(inscricao), [new GatilhoDaExigencia(0, inscricao.Codigo, _inscricao.Id, []), Gatilho(inscricao, 1, [Desconhecido])], NenhumDado);

        recusas.Should().ContainSingle().Which.Field.Should().Be("documentosExigidos.exigencias[1].condicoes[0][0].codigoDoDado");
    }

    private ConhecimentoDosDados ConhecimentoComGrupoConhecidoDepois(FormularioDeclarado inscricao) =>
        new(
            [ColetaDeTeste.Coleta(inscricao, Conhecido), ColetaDeTeste.ColetaComGrupo(inscricao, "dependentes", "nome_do_dependente")],
            CadastrosDeTeste.SemDadosNoCatalogo with { FaseDoCatalogoPorDado = new Dictionary<string, string> { ["nome_do_dependente"] = "HABILITACAO" } },
            [_inscricao, _habilitacao]);

    [Fact(DisplayName = "O campo do grupo de fase posterior que o gatilho não cita não é recusado; só o citado é")]
    public void CampoDoGrupoDeFasePosterior_SoERecusadoQuandoCitado()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = ConhecimentoComGrupoConhecidoDepois(inscricao);

        ConferenciaDosGatilhosDasExigencias.Conferir(
            conhecimento, [new GatilhoDaExigencia(0, inscricao.Codigo, _inscricao.Id, [Condicao(0, Conhecido)], "dependentes")], NenhumDado).Should().BeEmpty();
        ConferenciaDosGatilhosDasExigencias.Conferir(
            conhecimento, [new GatilhoDaExigencia(0, inscricao.Codigo, _inscricao.Id, [Condicao(0, "nome_do_dependente")], "dependentes")], NenhumDado)
            .Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
    }
}
