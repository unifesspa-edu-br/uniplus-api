namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDaDefinicaoDasRegrasDeDerivacao;

public sealed class DefinirRegrasDerivacaoTodasAsRecusasTests
{
    [Fact]
    public async Task Handle_RecusasEmTodasAsEtapas_PreservaOrdemEPosicoes()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararDadoDesativado(mocks);
        Result resultado = await HandleAsync(mocks, PedidoComRecusas(processo));

        ConferirTodasAsRecusas(resultado);
        processo.RegrasDerivacao.Should().BeEmpty();
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static void ConferirTodasAsRecusas(Result resultado) =>
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("configuracoes[0].regras[0].quando[0][1].valor", "PredicadoDnf.ValorForaDoDominio"),
            ("configuracoes[1].regras[0].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"),
            ("configuracoes[2]", "VinculoCatalogo.DadoDesativado"),
            ("[1].codigoDado", "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado"),
            ("[3].codigoDado", "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado"),
            ("[4].codigoDado", "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado"));

    private static DefinirRegrasDerivacaoCommand PedidoComRecusas(ProcessoSeletivo processo) => new(processo.Id,
    [
        ConfigDerivado(new RegraDerivacaoInput(0, [[Condicao("COR_RACA", "INVALIDO", "PRETA"), Condicao("COR_RACA", "IGUAL", "FORA")]], "AC")),
        ConfigDerivado(new RegraDerivacaoInput(0, null, "FORA")),
        new ConfiguracaoDerivacaoInput("DERIVADO_DESATIVADO", [new RegraDerivacaoInput(0, null, "A")]),
        ConfigDerivado(new RegraDerivacaoInput(0, null, "AC")),
        ConfigDerivado(new RegraDerivacaoInput(0, null, "AC")),
    ]);

    private static void PrepararDadoDesativado(Mocks mocks)
    {
        DadoCandidatoView dado = DadoDerivadoDoCatalogo("DERIVADO_DESATIVADO", "Dado desativado", TipoDoDado.Opcao,
            QuantidadeDeValores.ValorUnico, ["A"], [new DadoValorDominioViewItem("A", "A", 0, true)], FonteValoresDado.Catalogo)
        with
        { Ativo = false };
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([.. VocabularioSeed(), dado]));
    }

    [Fact]
    public async Task Handle_CondicaoMalformadaEValorForaDoDominio_InformaAmbasNasPosicoes()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DefinirRegrasDerivacaoCommand command = new(processo.Id,
        [ConfigDerivado(new RegraDerivacaoInput(0, [[Condicao("COR_RACA", "INVALIDO", "PRETA"), Condicao("COR_RACA", "IGUAL", "FORA")]], "AC"))]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("configuracoes[0].regras[0].quando[0][1].valor", "PredicadoDnf.ValorForaDoDominio"));
    }

    [Fact]
    public async Task Handle_OrdemInvalidaEContribuicaoForaDoDominio_InformaAsDuasRecusas()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new RegraDerivacaoInput(-1, null, "FORA"))]));

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].ordem", "RegraDerivacaoConfigurada.OrdemInvalida"),
            ("configuracoes[0].regras[0].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"));
    }

    [Fact]
    public async Task Handle_ContribuicaoRecusadaNaoGeraCoerenciaParaEla_InformaOutraRegra()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new(0, null, ""), new(1, null, "FORA"))]));

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].contribui", "RegraDerivacaoConfigurada.ContribuiEmBranco"),
            ("configuracoes[0].regras[1].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"));
    }

    [Fact]
    public async Task Handle_OrdensDiferentesDoPedido_ConservaAsPosicoesDasContribuicoes()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new(2, null, "FORA"), new(0, null, "OUTRO"))]));

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"),
            ("configuracoes[0].regras[1].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"));
    }

    [Theory]
    [InlineData(0, "configuracoes[0].regras[0].ordem", "RegraDerivacaoConfigurada.OrdemInvalida", "A ordem da regra não pode ser negativa.")]
    [InlineData(1, "configuracoes[0].codigoDado", "ConfiguracaoDerivacaoDado.DadoDesconhecido", "O dado não pertence ao vocabulário de dados do candidato.")]
    [InlineData(2, "configuracoes[0].regras", "ConfiguracaoDerivacaoDado.ContribuicaoIncoerenteComODominio", "O dado é categórico: toda regra contribui um código do domínio do dado.")]
    [InlineData(3, "configuracoes[0]", "VinculoCatalogo.DadoDesativado", "O dado do candidato 'Dado desativado' está desativado no catálogo e não aceita vínculo novo.")]
    [InlineData(4, "[1].codigoDado", "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado", "Há dado do candidato com mais de uma configuração de derivação neste processo.")]
    public async Task Handle_UmProblema_MantemCodigoEMensagem(int caso, string campo, string codigo, string mensagem)
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararDadoDesativado(mocks);
        Result resultado = await HandleAsync(mocks, PedidoComUmProblema(processo, caso));

        resultado.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e =>
            e.Field == campo && e.Error.Code == codigo && e.Error.Message == mensagem);
    }

    [Fact]
    public async Task Handle_CategoricoComEsemCodigo_ConfereCodigoPreenchido()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new(0, null, null), new(1, null, "FORA"))]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras", "ConfiguracaoDerivacaoDado.RegrasComESemCodigo"),
            ("configuracoes[0].regras[1].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"));
    }

    [Fact]
    public async Task Handle_DuasAutorreferenciasUmaMalformada_RetornaUmaAutorreferencia()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(
            new(0, [[Condicao(Derivado, "IGUAL", "AC"), Condicao(Derivado, "INVALIDO", "AC")]], "AC"),
            new(1, [[Condicao(Derivado, "IGUAL", "AC")]], "AC"))]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].quando[0][1].operador", "CondicaoDnf.OperadorInvalido"),
            ("configuracoes[0].regras", "RegrasDerivacaoDado.DerivacaoAutorreferente"));
    }

    [Theory]
    [InlineData("", "RegraDerivacaoConfigurada.ContribuiEmBranco")]
    [InlineData("X", "ConfiguracaoDerivacaoDado.RegrasComESemCodigo")]
    public async Task Handle_BooleanoComContribuicao_RecusaNaOrdemDaForma(string contribui, string codigo)
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DadoCandidatoView dado = DadoDerivadoDoCatalogo("BOOL", "Booleano", TipoDoDado.SimOuNao,
            QuantidadeDeValores.ValorUnico, null, [], null);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([.. VocabularioSeed(), dado]));
        RegraDerivacaoInput[] regras = contribui == "" ? [new(0, null, "")] : [new(0, null, null), new(1, null, contribui)];
        Result resultado = await HandleAsync(mocks, new(processo.Id, [new("BOOL", regras)]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(contribui == ""
            ? [("configuracoes[0].regras[0].contribui", codigo)]
            : [("configuracoes[0].regras", codigo), ("configuracoes[0].regras", "ConfiguracaoDerivacaoDado.ContribuicaoIncoerenteComODominio")]);
    }

    private static DefinirRegrasDerivacaoCommand PedidoComUmProblema(ProcessoSeletivo processo, int caso)
    {
        ConfiguracaoDerivacaoInput valida = ConfigDerivado(new RegraDerivacaoInput(0, null, "AC"));
        ConfiguracaoDerivacaoInput[] entradas = caso switch
        {
            0 => [ConfigDerivado(new RegraDerivacaoInput(-1, null, "AC"))],
            1 => [new("DESCONHECIDO", [new RegraDerivacaoInput(0, null, "AC")])],
            2 => [ConfigDerivado(new RegraDerivacaoInput(0, null, null))],
            3 => [new("DERIVADO_DESATIVADO", [new RegraDerivacaoInput(0, null, "A")])],
            _ => [valida, valida],
        };
        return new(processo.Id, entradas);
    }
}
