namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class ModeloFormularioRecusasDoDocumentoTests
{
    [Fact]
    public async Task Criar_DocumentoComDadoForaDoCatalogo_DevolveUmaRecusa()
    {
        DocumentoExigidoDoModeloInput documento = new(
            "INSCRICAO", "LAUDO_MEDICO", new IndeferimentoDoDocumentoDoModeloInput(false, "RETIRA_O_ACRESCIMO", []),
            Quando("DADO_FORA_DO_CATALOGO", true));
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0)) with
        {
            ConjuntoDeDocumentos = ConjuntoDeDocumentosDoModeloBuilder.Vazio().ComDocumentos(documento).Construir(),
        };

        Result<Guid> resultado = await new CenarioDoHandlerDoModelo().CriarAsync(conteudo);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[0].quando[0][0].dado", "PredicadoDnf.DadoDesconhecido"));
    }

    [Fact]
    public async Task Criar_RestricaoComDadoForaDoCatalogo_DevolveUmaRecusa()
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoCandidato opcao = Opcao();
        cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([cenario.Certificado, opcao]);
        DadoColetadoInput item = Montar("OPCAO", 1, "ESCOLHA_UNICA")
            .ComRestricoes(new RestricaoValorInput("OPCOES_DAS_RESPOSTAS", Dados: ["AUSENTE"])).Construir();

        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(Item("CERTIFICADO", 0), item));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("conteudo.itens[1].regras.restricoes[0].dados", "ItemFormulario.DadoDesconhecido"));
    }

    [Fact]
    public async Task Criar_MunicipiosComUfForaDoCatalogo_DevolveUmaRecusa()
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoCandidato municipio = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("MUNICIPIO", "Município", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Municipios, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;
        Aprovar(municipio);
        cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([cenario.Certificado, municipio]);
        DadoColetadoInput item = Montar("MUNICIPIO", 1, "MUNICIPIO")
            .ComRestricoes(new RestricaoValorInput("MUNICIPIOS_DA_UF", Dados: ["AUSENTE"])).Construir();
        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(Item("CERTIFICADO", 0), item));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("conteudo.itens[1].regras.restricoes[0].dados", ItemFormularioErrorCodes.DadoDesconhecido));
    }

    [Fact]
    public async Task Criar_OpcoesComDadoAusenteEOutroDominio_DevolveDuasRecusas()
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoCandidato opcao = Opcao();
        cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([cenario.Certificado, opcao]);
        DadoColetadoInput item = Montar("OPCAO", 1, "ESCOLHA_UNICA")
            .ComRestricoes(new RestricaoValorInput("OPCOES_DAS_RESPOSTAS", Dados: ["AUSENTE", "CERTIFICADO"])).Construir();
        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(Item("CERTIFICADO", 0), item));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("conteudo.itens[1].regras.restricoes[0].dados", ItemFormularioErrorCodes.DadoDesconhecido),
            ("conteudo.itens[1].regras.restricoes[0].dados", ItemFormularioErrorCodes.OpcoesDeOutroDominio));
    }

    [Fact]
    public async Task Criar_DocumentosComDadosAusenteEDoCatalogoNaoColetado_DevolveAsDuasRecusas()
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoCandidato outro = Declarado("OUTRO");
        Aprovar(outro);
        cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([cenario.Certificado, outro]);
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0)) with
        { ConjuntoDeDocumentos = ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(Documento("AUSENTE"), Documento("OUTRO")) };
        Result<Guid> resultado = await cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[0].quando[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[1].quando[0][0].dado", "GrafoFormulario.CitaDadoNaoConhecido"));
    }

    [Fact]
    public async Task Criar_DocumentoPorOpcaoComDadoForaDoCatalogo_DevolveUmaRecusa()
    {
        DocumentoExigidoDoModeloInput documento = Documento("CERTIFICADO") with { PorOpcao = new ExigenciaPorOpcaoInput("AUSENTE", []) };
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0)) with
        { ConjuntoDeDocumentos = ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(documento) };
        Result<Guid> resultado = await new CenarioDoHandlerDoModelo().CriarAsync(conteudo);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[0].porOpcao.dadoCodigo", "ItemFormulario.DadoDesconhecido"));
    }

    [Theory]
    [InlineData("item", "conteudo.itens[0].regras.exibicao[0][0].dado")]
    [InlineData("pagina", "conteudo.paginas[0].exibicao[0][0].dado")]
    public async Task Criar_ExibicaoComDadoForaDoCatalogo_DevolveUmaRecusa(string parte, string campo)
    {
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0));
        conteudo = parte == "item"
            ? conteudo with { Itens = [Montar("CERTIFICADO", 0).ExibidoQuando(Quando("AUSENTE", true)).Construir()] }
            : conteudo with { Paginas = [conteudo.Paginas![0] with { Exibicao = Quando("AUSENTE", true) }, conteudo.Paginas[1]] };
        Result<Guid> resultado = await new CenarioDoHandlerDoModelo().CriarAsync(conteudo);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal((campo, "PredicadoDnf.DadoDesconhecido"));
    }

    [Theory]
    [InlineData("AUSENTE", "conteudo.termos[0].regras.exibicao[0][0].dado", "PredicadoDnf.DadoDesconhecido")]
    [InlineData("OUTRO", "conteudo", "GrafoFormulario.CitaDadoNaoConhecido")]
    public async Task Criar_TermoComCitacaoNaoColetada_DevolveRecusa(string dado, string campo, string codigo)
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoCandidato outro = Declarado("OUTRO");
        Aprovar(outro);
        cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([cenario.Certificado, outro]);
        Guid termoId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid versaoId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        cenario.Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(
            [new VersaoTermoConsentimentoView(termoId, versaoId, "TERMO", 1, new ConteudoDaVersaoDoTermo("Termo", "Texto", "Base", "hash"))]);
        TermoExigidoInput termo = new("TERMO", 0, new VersaoDoTermoInput(termoId, versaoId), new(new ObrigatoriedadeInput("SEMPRE"), Quando(dado, true)));
        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(Item("CERTIFICADO", 0)) with { Termos = [termo] });
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal((campo, codigo));
    }

    private static DocumentoExigidoDoModeloInput Documento(string dado) =>
        new("INSCRICAO", "LAUDO_MEDICO", new IndeferimentoDoDocumentoDoModeloInput(false, "RETIRA_O_ACRESCIMO", []), Quando(dado, true));

    private static DadoCandidato Opcao()
    {
        DadoCandidato dado = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("OPCAO", "Opção", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;
        Aprovar(dado);
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        return dado;
    }
}
