namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class CondicoesDosCamposRecusadosDoModeloTests
{
    private readonly CenarioDoHandlerDoModelo _cenario = new();

    public CondicoesDosCamposRecusadosDoModeloTests()
    {
        DadoCandidato condicao = CatalogoDeDadosBuilder.Declarado("CONDICAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        condicao.AdicionarValorDominio("A", "Opção A", 0, ativo: true).IsSuccess.Should().BeTrue();
        Aprovar(condicao);
        _cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(
            [_cenario.Certificado, _cenario.MaiorIdade, _cenario.SemRenda, _cenario.Idade, condicao]);
    }

    [Fact]
    public async Task Criar_RotuloVazioEExibicaoInvalida_DevolveAsDuasRecusas()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0).ComRotulo(string.Empty)
            .ExibidoQuando(Quando("CONDICAO", "INVALIDO")).Construir();

        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.itens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio));
        await _cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Criar_CampoDeGrupoComOrdemEExibicaoInvalidas_DevolveAsDuasRecusas()
    {
        DadoColetadoInput campo = Montar("DECLARA_IRPF_MEMBRO_FAMILIA", -1).NaSecao(null)
            .ExibidoQuando(Quando("CONDICAO", "INVALIDO")).Construir();
        Result<Guid> resultado = await _cenario.CriarAsync(ComComposicao(campo));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.grupos[0].subitens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.grupos[0].subitens[0].ordem", ItemFormularioErrorCodes.OrdemInvalida));
    }

    [Fact]
    public async Task Criar_DadoNaoColetavelEObrigatoriedadeInvalida_DevolveAsDuasRecusas()
    {
        DadoColetadoInput item = Montar("IDADE", 0, "SIM_OU_NAO")
            .ComObrigatoriedade("QUANDO", Quando("CONDICAO", "INVALIDO")).Construir();
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoNaoColetavel),
            ("conteudo.itens[0].regras.obrigatoriedade.predicado[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo", "GrafoFormulario.CitaDadoNaoConhecido"));
    }

    [Fact]
    public async Task Criar_TipoIncompativelECondicaoDaOpcaoInvalida_ConfereACondicao()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0, "NUMERO")
            .ComRestricoes(new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["A"], Quando("CONDICAO", "INVALIDO"))]))
            .Construir();
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio),
            ("conteudo.itens[0].regras.restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.itens[0].regras.restricoes[0]", ItemFormularioErrorCodes.RestricaoIncoerente));
    }

    [Fact]
    public async Task Criar_SomenteRotuloVazio_MantemARecusa()
    {
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(ItemSemRotulo("CERTIFICADO", 0)));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio));
    }
    [Fact]
    public async Task Criar_TipoDesconhecidoECondicaoDaOpcaoInvalida_ConfereACondicao()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0, "DESCONHECIDO")
            .ComRestricoes(new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["A"], Quando("CONDICAO", "INVALIDO"))]))
            .Construir();
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.tipoDeCampo", "ItemFormulario.TipoDeCampoInvalido"),
            ("conteudo.itens[0].regras.restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Criar_DadoInexistenteECondicaoDaOpcaoInvalida_ConfereACondicao()
    {
        DadoColetadoInput item = Montar("INEXISTENTE", 0, "ESCOLHA_UNICA")
            .ComRestricoes(new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["A"], Quando("CONDICAO", "INVALIDO"))]))
            .Construir();
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido),
            ("conteudo.itens[0].regras.restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo", "GrafoFormulario.CitaDadoNaoConhecido"));
    }
    [Fact]
    public async Task Criar_CampoComRecusasEmTodasAsRegras_DevolveNaOrdem()
    {
        DadoColetadoInput item = CampoComRecusasEmTodasAsRegras();
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio),
            ("conteudo.itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.itens[0].regras.obrigatoriedade.predicado[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.itens[0].regras.restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.itens[0].regras.impedimento.quando[0][0].valor", PredicadoDnfErrorCodes.ValorIncompativelComTipo),
            ("conteudo.itens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio),
            ("conteudo.itens[0].regras.impedimento", "ItemFormulario.ImpedimentoForaDaInscricao"));
    }
    [Fact]
    public async Task Criar_CondicaoMalformadaEOutraForaDoDominio_ConfereAPosicaoAceita()
    {
        CondicaoPrecondicaoInput[] condicoes =
        [
            new("CONDICAO", "INVALIDO", JsonSerializer.SerializeToElement("A")),
            new("CONDICAO", "IGUAL", JsonSerializer.SerializeToElement("INVALIDO")),
        ];
        DadoColetadoInput item = Montar("CERTIFICADO", 0).ExibidoQuando([condicoes]).Construir();
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.itens[0].regras.exibicao[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Criar_ValoresAusentesECondicaoDaOpcaoInvalida_ConfereACondicao()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0, "ESCOLHA_UNICA")
            .ComRestricoes(new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(null!, Quando("CONDICAO", "INVALIDO"))]))
            .Construir();
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].regras.restricoes[0].entradas[0].valores", "uniplus.validacao.obrigatorio"),
            ("conteudo.itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio),
            ("conteudo.itens[0].regras.restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    private static DadoColetadoInput CampoComRecusasEmTodasAsRegras() =>
        Montar("CERTIFICADO", 0, "ESCOLHA_UNICA").ComRotulo(string.Empty)
            .ExibidoQuando(Quando("CONDICAO", "INVALIDO"))
            .ComObrigatoriedade("QUANDO", Quando("CONDICAO", "INVALIDO"))
            .ComRestricoes(new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["A"], Quando("CONDICAO", "INVALIDO"))]))
            .ComImpedimento(new ImpedimentoInput(Quando("CERTIFICADO", "INVALIDO"), "Mensagem"))
            .Construir();
}
