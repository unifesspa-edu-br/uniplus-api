namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class CitacoesOrfasComCalculadoTests
{
    private const string Modalidade = "MODALIDADE_CONVOCACAO";
    private const string Resposta = "TEM_RENDA";
    private const string Derivado = "REGIME_DE_VAGA";
    private static readonly CatalogoDosDadosCitados Catalogo = FormularioDeTeste.CatalogoDeTeste with
    {
        DadosCalculados = [Modalidade],
        FaseDoCatalogoPorDado = new Dictionary<string, string> { [Modalidade] = "HABILITACAO" },
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefinirDadosColetados_RemoveRespostaDeDerivado_Recusa(bool substituir)
    {
        ProcessoSeletivo processo = ComCitacao(Derivado);
        Result resultado = processo.DefinirDadosColetados(CodigoDaInscricao(), substituir ? [Item("COR_RACA", 0)] : [], Catalogo);
        DomainError? erro = resultado.Error;
        Assert.NotNull(erro);
        erro.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        processo.Declaracao().Coleta.Itens.Should().Contain(item => item.DadoCodigo == Resposta);
    }

    [Fact]
    public void RemoverFormulario_RemoveRespostaDeDerivado_Recusa()
    {
        ProcessoSeletivo processo = ComCitacao(Derivado);
        Result resultado = processo.RemoverFormulario(CodigoDaInscricao(), Catalogo);
        DomainError? erro = resultado.Error;
        Assert.NotNull(erro);
        erro.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao).Should().NotBeNull();
    }

    [Fact]
    public void DefinirDadosColetados_MantemRespostaDeDerivado_Aceita()
    {
        ProcessoSeletivo processo = ComCitacao(Derivado);
        Result resultado = processo.DefinirDadosColetados(CodigoDaInscricao(), [Item(Resposta, 0), Item("COR_RACA", 1)], Catalogo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact]
    public void DefinirDadosColetados_CitaSomenteCalculado_AceitaRemocao()
    {
        ProcessoSeletivo processo = ComCitacao(Modalidade);
        Result resultado = processo.DefinirDadosColetados(CodigoDaInscricao(), [], Catalogo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact]
    public void AplicarModelo_RemoveRespostaDeDerivado_Recusa()
    {
        ProcessoSeletivo processo = ComCitacao(Derivado);
        CopiaDeModeloDeFormulario copia = new(CodigoDaInscricao(), new("Formulário", FormularioDeTeste.Paginas(), [], [], []), [],
            new ModeloDeOrigem(Guid.CreateVersion7(), "MODELO", "Modelo"))
        { CatalogoDosDados = Catalogo };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        processo.Declaracao().Coleta.Itens.Should().Contain(item => item.DadoCodigo == Resposta);
    }

    private static ProcessoSeletivo ComCitacao(string citado)
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item(Resposta, 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([Derivacao()]).IsSuccess.Should().BeTrue();
        Result gravacao = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [ItemQueCita("COMPROVANTE_RENDA", 0, citado)], Catalogo);
        gravacao.IsSuccess.Should().BeTrue(string.Join("; ", gravacao.Errors.Select(static e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}")));
        return processo;
    }

    private static ConfiguracaoDerivacaoDado Derivacao() => ConfiguracaoDerivacaoDado.Criar(Derivado,
        [RegraDerivacaoConfigurada.Criar(0, "AC", [Condicao(0, Modalidade), Condicao(1, Resposta)]).Value!]).Value!;

    private static CondicaoRegraDerivacao Condicao(int ordem, string dado) =>
        CondicaoRegraDerivacao.Criar(ordem, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;

    private static CodigoDoFormulario CodigoDaInscricao() =>
        FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao);
}
