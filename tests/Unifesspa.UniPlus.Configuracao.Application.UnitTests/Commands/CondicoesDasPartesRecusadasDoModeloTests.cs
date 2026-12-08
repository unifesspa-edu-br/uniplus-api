namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class CondicoesDasPartesRecusadasDoModeloTests
{
    private static readonly Guid TermoId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid VersaoId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly CenarioDoHandlerDoModelo _cenario = new();

    public CondicoesDasPartesRecusadasDoModeloTests()
    {
        _cenario.Termos.ListarVersoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(VersaoId)), Arg.Any<CancellationToken>()).Returns(
            [new VersaoTermoConsentimentoView(TermoId, VersaoId, "TERMO", 1, new ConteudoDaVersaoDoTermo("Termo", "Texto", "Base", "hash"))]);
        DadoCandidato dado = CatalogoDeDadosBuilder.Declarado("CONDICAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        dado.AdicionarValorDominio("A", "Opção A", 0, ativo: true).IsSuccess.Should().BeTrue();
        Aprovar(dado);
        _cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(
            [_cenario.Certificado, _cenario.MaiorIdade, _cenario.SemRenda, _cenario.Idade, dado]);
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicoes =>
        [[new("CONDICAO", "INVALIDO", JsonSerializer.SerializeToElement("A")),
          new("CONDICAO", "IGUAL", JsonSerializer.SerializeToElement("INVALIDO"))]];

    [Fact]
    public async Task Criar_PaginaComCondicoesInvalidas_ConfereCadaCondicao()
    {
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0));
        conteudo = conteudo with { Paginas = [conteudo.Paginas![0] with { Exibicao = Condicoes }, conteudo.Paginas[1]] };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.paginas[0].exibicao[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
        await _cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData("termo", "termos[0].regras.exibicao")]
    [InlineData("termoObrigatorio", "termos[0].regras.obrigatoriedade.predicado")]
    [InlineData("grupo", "grupos[0].regras.exibicao")]
    [InlineData("grupoObrigatorio", "grupos[0].regras.obrigatoriedade.predicado")]
    [InlineData("documento", "conjuntoDeDocumentos.documentosExigidos[0].quando")]
    [InlineData("documentoGrupo", "conjuntoDeDocumentos.gruposDeDocumentos[0].documentos[0].quando")]
    public async Task Criar_ParteComCondicoesInvalidas_ConfereCadaCondicao(string parte, string caminho)
    {
        Result<Guid> resultado = await _cenario.CriarAsync(ConteudoComParte(parte));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"conteudo.{caminho}[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ($"conteudo.{caminho}[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
        await _cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Criar_TermoRecusadoComVersaoInexistente_ConfereVersao()
    {
        _cenario.Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        Result<Guid> resultado = await _cenario.CriarAsync(ConteudoComTermo(false));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.termos[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.termos[0].regras.exibicao[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.termos[0].termo.versaoId", ModeloFormularioErrorCodes.TermoVersaoNaoEncontrada));
    }

    [Fact]
    public async Task Criar_PaginasLidasERecusada_ConfereNaOrdemDoPedido()
    {
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0));
        PaginaDoFormularioInput pagina = conteudo.Paginas![0];
        conteudo = conteudo with
        {
            Paginas = [pagina with { Exibicao = Quando("CONDICAO", "INVALIDO") },
            pagina with { Codigo = "OUTRA", Ordem = 1, Exibicao = Condicoes },
            pagina with { Codigo = "TERCEIRA", Ordem = 2, Exibicao = Quando("CONDICAO", "INVALIDO") }, conteudo.Paginas[1] with { Ordem = 3 }]
        };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[1].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.paginas[0].exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.paginas[1].exibicao[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.paginas[2].exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Criar_TermosLidosERecusado_ConfereNaOrdemDoPedido()
    {
        ConteudoDoModeloInput conteudo = ConteudoComTermo(false);
        TermoExigidoInput termo = conteudo.Termos![0];
        ExibicaoEObrigatoriedadeInput regras = Regras(false) with { Exibicao = Quando("CONDICAO", "INVALIDO") };
        conteudo = conteudo with
        {
            Termos = [termo with { Regras = regras }, termo with { Codigo = "OUTRO", Ordem = 1 },
            termo with { Codigo = "TERCEIRO", Ordem = 2, Regras = regras }]
        };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.termos[1].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.termos[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.termos[1].regras.exibicao[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.termos[2].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Criar_DocumentosLidosERecusado_ConfereNaOrdemDoPedido()
    {
        DocumentoExigidoDoModeloInput documento = new("INSCRICAO", "LAUDO_MEDICO", new(true, "RETIRA_O_ACRESCIMO", []), Quando("CONDICAO", "INVALIDO"));
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0)) with
        {
            ConjuntoDeDocumentos =
            new([documento, documento with { Quando = Condicoes }], [new(Documentos: [documento])])
        };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[1].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[1].quando[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.conjuntoDeDocumentos.gruposDeDocumentos[0].documentos[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Criar_DocumentoRecusadoComDadoPorOpcaoDesconhecido_ConfereODado()
    {
        DocumentoExigidoDoModeloInput documento = new("INSCRICAO", "LAUDO_MEDICO", new(true, "RETIRA_O_ACRESCIMO", []), Condicoes,
            PorOpcao: new("NAO_EXISTE", []));
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(Item("CERTIFICADO", 0)) with { ConjuntoDeDocumentos = new([documento], []) });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[0].quando[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.conjuntoDeDocumentos.documentosExigidos[0].porOpcao.dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido));
    }

    [Fact]
    public async Task Criar_PaginaRecusadaComDadoDesativado_ConfereVinculo()
    {
        DadoCandidato desativado = Declarado("DESATIVADO");
        Aprovar(desativado);
        desativado.Desativar().IsSuccess.Should().BeTrue();
        _cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([_cenario.Certificado, desativado]);
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0));
        conteudo = conteudo with { Paginas = [conteudo.Paginas![0] with { Exibicao = CondicoesComCertificado() }, conteudo.Paginas[1]] };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            (null, VinculoCatalogoErrorCodes.DadoDesativado));
    }

    [Fact]
    public async Task Criar_GrupoRecusadoComCampoDesconhecido_ConfereGrupoAntesDoCampo()
    {
        ConteudoDoModeloInput conteudo = ComComposicao(Campo("NAO_EXISTE", 0));
        conteudo = conteudo with { Grupos = [conteudo.Grupos![0] with { Regras = Regras(false) }] };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.grupos[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.grupos[0].regras.exibicao[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("conteudo.grupos[0].subitens[0].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido));
    }

    [Theory]
    [InlineData(false, "exibicao")]
    [InlineData(true, "obrigatoriedade.predicado")]
    public void Ler_GrupoComCondicaoMalformadaEAutorreferencia_RecusaAmbas(bool obrigatorio, string caminho)
    {
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> condicoes =
            [[new("CERTIFICADO", "INVALIDO", JsonSerializer.SerializeToElement(true)),
              new("DECLARA_IRPF_MEMBRO_FAMILIA", "IGUAL", JsonSerializer.SerializeToElement(true))]];
        ConteudoDoModeloInput conteudo = ComComposicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0));
        ExibicaoEObrigatoriedadeInput regras = obrigatorio ? new(new("QUANDO", condicoes), null) : new(new("SEMPRE"), condicoes);
        conteudo = conteudo with { Grupos = [conteudo.Grupos![0] with { Regras = regras }] };
        LeituraDoConteudo leitura = new(new Dictionary<string, string>(StringComparer.Ordinal));
        leitura.Ler(conteudo);
        leitura.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"grupos[0].regras.{caminho}[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ($"grupos[0].regras.{caminho}", GrupoFormularioErrorCodes.RegraAutorreferente));
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> CondicoesComCertificado() =>
        [[new("DESATIVADO", "INVALIDO", JsonSerializer.SerializeToElement(true)), new("DESATIVADO", "IGUAL", JsonSerializer.SerializeToElement(true))]];

    private static ConteudoDoModeloInput ConteudoComParte(string parte) => parte switch
    {
        "termo" or "termoObrigatorio" => ConteudoComTermo(parte == "termoObrigatorio"),
        "grupo" or "grupoObrigatorio" => ConteudoComGrupo(parte == "grupoObrigatorio"),
        _ => ConteudoComDocumento(parte == "documentoGrupo"),
    };

    private static ExibicaoEObrigatoriedadeInput Regras(bool obrigatorio) => obrigatorio
        ? new(new ObrigatoriedadeInput("QUANDO", Condicoes), null)
        : new(new ObrigatoriedadeInput("SEMPRE"), Condicoes);

    private static ConteudoDoModeloInput ConteudoComTermo(bool obrigatorio)
    {
        TermoExigidoInput termo = Unifesspa.UniPlus.Testes.Compartilhado.EntradaDoTermoExigidoDeTeste.Exigindo("LGPD", 0)
            .DaVersao(TermoId, VersaoId).Construir() with
        { Regras = Regras(obrigatorio) };
        return Conteudo(Item("CERTIFICADO", 0)) with { Termos = [termo] };
    }

    private static ConteudoDoModeloInput ConteudoComGrupo(bool obrigatorio)
    {
        ConteudoDoModeloInput conteudo = ComComposicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0));
        return conteudo with { Grupos = [conteudo.Grupos![0] with { Regras = Regras(obrigatorio) }] };
    }

    private static ConteudoDoModeloInput ConteudoComDocumento(bool emGrupo)
    {
        DocumentoExigidoDoModeloInput documento = new("INSCRICAO", "LAUDO_MEDICO", new(true, "RETIRA_O_ACRESCIMO", []), Condicoes);
        ConjuntoDeDocumentosDoModeloInput conjunto = emGrupo ? new([], [new(Documentos: [documento])]) : new([documento], []);
        return Conteudo(Item("CERTIFICADO", 0)) with { ConjuntoDeDocumentos = conjunto };
    }

}
