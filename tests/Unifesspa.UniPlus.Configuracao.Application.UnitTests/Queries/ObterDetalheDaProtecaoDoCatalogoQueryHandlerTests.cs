namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.CatalogoDeProtecaoDeTeste;

/// <summary>
/// O item da fila da proteção de dados visto por inteiro, no cadastro a que pertence (ADR-0153), com o ciclo e as
/// manifestações técnicas vigentes (ADR-0163).
/// </summary>
public sealed class ObterDetalheDaProtecaoDoCatalogoQueryHandlerTests
{
    private readonly ITipoDocumentoRepository _tipos = Substitute.For<ITipoDocumentoRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IAtoDaProtecaoDoCatalogoRepository _atos = Substitute.For<IAtoDaProtecaoDoCatalogoRepository>();
    private readonly IManifestacaoDaProtecaoRepository _manifestacoes = Substitute.For<IManifestacaoDaProtecaoRepository>();

    [Fact(DisplayName = "O dado sai com o bloco do dado e sem o do tipo de documento")]
    public async Task Dado_SaiComOBlocoDoDado()
    {
        DadoCandidato dado = NovoDado();
        _dados.ObterPorIdParaLeituraAsync(dado.Id, Arg.Any<CancellationToken>()).Returns(dado);

        DetalheDaProtecaoDoCatalogoDto? detalhe = await ObterAsync(CadastroDaProtecaoDoCatalogo.Dado, dado.Id);

        detalhe!.Tipo.Should().Be("DADO_DO_CANDIDATO");
        detalhe.Descricao.Should().Be("Descrição do dado.");
        detalhe.Dado.Should().NotBeNull();
        detalhe.Dado!.Dominio.Codigo.Should().Be("SIM_OU_NAO");
        detalhe.Dado.Valores.Should().BeEmpty();
        detalhe.TipoDocumento.Should().BeNull();
        await _tipos.DidNotReceive().ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O tipo de documento sai com o bloco do tipo e sem o do dado")]
    public async Task Tipo_SaiComOBlocoDoTipo()
    {
        TipoDocumento tipo = NovoTipo();
        _tipos.ObterPorIdParaLeituraAsync(tipo.Id, Arg.Any<CancellationToken>()).Returns(tipo);

        DetalheDaProtecaoDoCatalogoDto? detalhe = await ObterAsync(CadastroDaProtecaoDoCatalogo.TipoDocumento, tipo.Id);

        detalhe!.Tipo.Should().Be("TIPO_DOCUMENTO");
        detalhe.TipoDocumento!.Categoria.Should().Be("SAUDE");
        detalhe.Dado.Should().BeNull();
        await _dados.DidNotReceive().ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O detalhe traz todos os atos do item, sem o identificador de quem agiu")]
    public async Task Detalhe_TrazOsAtosDoItem()
    {
        TipoDocumento tipo = NovoTipo();
        _tipos.ObterPorIdParaLeituraAsync(tipo.Id, Arg.Any<CancellationToken>()).Returns(tipo);
        _atos.ListarDoItemAsync(CadastroDoCatalogo.TipoDocumento, tipo.Id, Arg.Any<CancellationToken>()).Returns(
        [
            AtoDaProtecaoDoCatalogo.Registrar(Retrato(tipo), AtoDaProtecao.Solicitacao, new AtorDoAto(Emissor, Isabella, "Isabella Priscila Figueiredo"), Agora),
            AtoDaProtecaoDoCatalogo.RegistrarDecisao(Retrato(tipo), Ajuste("Traz dado de saúde."), ItemSobAprovacaoBuilder.Lucia, Agora.AddHours(1)),
        ]);

        DetalheDaProtecaoDoCatalogoDto? detalhe = await ObterAsync(CadastroDaProtecaoDoCatalogo.TipoDocumento, tipo.Id);

        detalhe!.Atos.Select(a => (a.Ato, a.AtorNome, a.ClassificacaoRecomendada?.Codigo, a.Justificativa, a.Ciclo)).Should().Equal(
            ("SOLICITACAO", "Isabella Priscila Figueiredo", null, null, 1),
            ("AJUSTE_RECOMENDADO", "Lúcia Bruna Maya Almeida", "SENSIVEL", "Traz dado de saúde.", 1));
    }

    [Fact(DisplayName = "O detalhe traz o ciclo, o estado das manifestações e as vigentes do ciclo corrente")]
    public async Task Detalhe_TrazAsManifestacoesVigentes()
    {
        ItemSobAprovacaoBuilder montagem = new ItemSobAprovacaoBuilder().Solicitado()
            .ComManifestacao("RECOMENDA_NAO_USO").ComManifestacao("RECOMENDA_APROVACAO", texto: null).ComManifestacao("RECOMENDA_AJUSTE", autor: ItemSobAprovacaoBuilder.Lucia);
        DadoCandidato dado = montagem.Dado();
        _dados.ObterPorIdParaLeituraAsync(dado.Id, Arg.Any<CancellationToken>()).Returns(dado);
        _manifestacoes.ListarDoCicloAsync(new ItemDaProtecao(CadastroDoCatalogo.Dado, dado.Id), dado.Aprovacao.Ciclo, Arg.Any<CancellationToken>())
            .Returns(montagem.Eventos);

        DetalheDaProtecaoDoCatalogoDto? detalhe = await ObterAsync(CadastroDaProtecaoDoCatalogo.Dado, dado.Id);

        (detalhe!.Aprovacao.Ciclo, detalhe.Aprovacao.ManifestacaoDesfavoravel, detalhe.Aprovacao.ManifestadaEm).Should().Be((1, true, montagem.Eventos[^1].Instante));
        detalhe.ManifestacoesVigentes.Select(m => (m.Parecer, m.AutorNome, m.SubstituiId, m.Situacao)).Should().Equal(
            ("RECOMENDA_APROVACAO", "Kevin Anderson Carvalho", montagem.Eventos[0].Id, "VIGENTE"),
            ("RECOMENDA_AJUSTE", "Lúcia Bruna Maya Almeida", (Guid?)null, "VIGENTE"));
    }

    [Fact(DisplayName = "O item sem atos sai com a lista vazia")]
    public async Task Detalhe_SemAtos_ListaVazia()
    {
        DadoCandidato dado = NovoDado();
        _dados.ObterPorIdParaLeituraAsync(dado.Id, Arg.Any<CancellationToken>()).Returns(dado);
        _atos.ListarDoItemAsync(CadastroDoCatalogo.Dado, dado.Id, Arg.Any<CancellationToken>()).Returns([]);

        (await ObterAsync(CadastroDaProtecaoDoCatalogo.Dado, dado.Id))!.Atos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado que não existe recusa com o erro de dado do candidato não encontrado")]
    public async Task DadoInexistente_RecusaComDadoDoCandidatoNaoEncontrado()
    {
        Result<DetalheDaProtecaoDoCatalogoDto> resultado = await ResultadoAsync(CadastroDaProtecaoDoCatalogo.Dado, Guid.NewGuid());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.NaoEncontrado);
    }

    [Fact(DisplayName = "O tipo de documento que não existe recusa com o erro de tipo de documento não encontrado")]
    public async Task TipoInexistente_RecusaComTipoDeDocumentoNaoEncontrado()
    {
        Result<DetalheDaProtecaoDoCatalogoDto> resultado = await ResultadoAsync(CadastroDaProtecaoDoCatalogo.TipoDocumento, Guid.NewGuid());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.NaoEncontrado);
    }

    private async Task<DetalheDaProtecaoDoCatalogoDto?> ObterAsync(CadastroDaProtecaoDoCatalogo cadastro, Guid id)
    {
        Result<DetalheDaProtecaoDoCatalogoDto> resultado = await ResultadoAsync(cadastro, id);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value;
    }

    private Task<Result<DetalheDaProtecaoDoCatalogoDto>> ResultadoAsync(CadastroDaProtecaoDoCatalogo cadastro, Guid id) =>
        ObterDetalheDaProtecaoDoCatalogoQueryHandler.Handle(
            new ObterDetalheDaProtecaoDoCatalogoQuery(cadastro, id), _tipos, _dados, _atos, _manifestacoes, CancellationToken.None);

    private static DecisaoFundamentada Ajuste(string justificativa) =>
        new(AtoDaProtecao.AjusteRecomendado, ClassificacaoDeProtecao.Sensivel, Fundamentacao.Analisar(justificativa));
}
