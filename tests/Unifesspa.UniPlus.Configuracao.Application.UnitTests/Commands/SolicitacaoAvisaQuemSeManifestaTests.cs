namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.CatalogoDeProtecaoDeTeste;

/// <summary>
/// A solicitação avisa também quem tem a permissão de se manifestar (UNI-REQ-0373): um e-mail por pessoa e por
/// solicitação, sem nome de pessoa; a falta de quem possa se manifestar não impede a solicitação.
/// </summary>
public sealed class SolicitacaoAvisaQuemSeManifestaTests
{
    private const string Kevin = "kevin@example.org";
    private const string Lucia = "lucia@example.org";

    private readonly ITipoDocumentoRepository _tipos = Substitute.For<ITipoDocumentoRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly RegistroDeEmailsDeTeste _registro = new();

    [Fact(DisplayName = "Cada titular da permissão de se manifestar recebe um único e-mail da solicitação, sem nome de pessoa")]
    public async Task Solicitar_AvisaCadaQuemSeManifestaUmaVez()
    {
        (Result<SolicitacaoDaProtecaoDto> resposta, IEnumerable<object> mensagens) = await SolicitarAsync([Caroline], [Kevin, Lucia]);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        mensagens.Should().AllBeOfType<EntregarEmail>().And.HaveCount(_registro.Emails.Count);
        EnviarEmail[] aQuemSeManifesta = [.. _registro.Emails.Where(static e => e.Finalidade == "catalogo.protecao.solicitacao.manifestacao")];
        aQuemSeManifesta.Select(static e => e.Destinatario).OrderBy(static x => x, StringComparer.Ordinal).SequenceEqual(new[] { Kevin, Lucia }.OrderBy(static x => x, StringComparer.Ordinal)).Should().BeTrue("os destinatários esperados foram registrados");
        aQuemSeManifesta.All(e => e.CorpoTexto.Contains("1 tipo de documento") && !e.CorpoTexto.Contains(Isabella) && !e.CorpoTexto.Contains("Laudo"))
            .Should().BeTrue("os textos esperados não contêm dados pessoais nem nomes de itens");
    }

    [Fact(DisplayName = "Sem ninguém com a permissão de se manifestar a solicitação segue, com o aviso só a quem aprova")]
    public async Task Solicitar_SemQuemSeManifeste_NaoRecusa()
    {
        (Result<SolicitacaoDaProtecaoDto> resposta, IEnumerable<object> mensagens) = await SolicitarAsync([Caroline], []);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<EntregarEmail>();
        _registro.Emails.Select(static e => e.Destinatario).SequenceEqual([Caroline]).Should().BeTrue("o destinatário esperado foi registrado");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quem já é avisado como aprovador não recebe o segundo e-mail como quem se manifesta")]
    public async Task Solicitar_QuemAprovaENaoRecebeDoisEmails()
    {
        (_, IEnumerable<object> mensagens) = await SolicitarAsync([Caroline], [Caroline.ToUpperInvariant(), Kevin]);

        mensagens.Should().AllBeOfType<EntregarEmail>().And.HaveCount(_registro.Emails.Count);
        _registro.Emails.Select(static e => e.Destinatario).OrderBy(static x => x, StringComparer.Ordinal).SequenceEqual(new[] { Caroline, Kevin }.OrderBy(static x => x, StringComparer.Ordinal)).Should().BeTrue("os destinatários esperados foram registrados");
    }

    [Fact(DisplayName = "A solicitação recusada por falta de quem aprove não avisa quem se manifesta")]
    public async Task Solicitar_SemQuemAprove_NaoAvisaNinguem()
    {
        (Result<SolicitacaoDaProtecaoDto> resposta, IEnumerable<object> mensagens) = await SolicitarAsync([], [Kevin]);

        resposta.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os avisos da solicitação nomeiam o Representante do controlador e o Gestor de proteção de dados e qualificam o catálogo")]
    public async Task Solicitar_TextosNomeiamOsPapeis()
    {
        (_, IEnumerable<object> mensagens) = await SolicitarAsync([Caroline], [Kevin]);

        mensagens.Should().AllBeOfType<EntregarEmail>().And.HaveCount(_registro.Emails.Count);
        EnviarEmail[] avisos = [.. _registro.Emails];
        EnviarEmail aQuemDecide = avisos.Single(static e => e.Finalidade == "catalogo.protecao.solicitacao");
        EnviarEmail aQuemSeManifesta = avisos.Single(static e => e.Finalidade == "catalogo.protecao.solicitacao.manifestacao");
        aQuemDecide.Assunto.Contains("aguardam a decisão do Representante do controlador").Should().BeTrue("o assunto esperado foi registrado");
        aQuemSeManifesta.Assunto.Contains("manifestação do Gestor de proteção de dados").Should().BeTrue("o assunto esperado foi registrado");
        aQuemSeManifesta.CorpoTexto.Contains("a decisão cabe ao Representante do controlador").Should().BeTrue("o texto esperado foi registrado");
        avisos.All(static e => CatalogoQualificado(e.Assunto) && CatalogoQualificado(e.CorpoTexto) && CatalogoQualificado(e.CorpoHtml))
            .Should().BeTrue("os avisos devem qualificar o catálogo");
    }

    // O texto fala do catálogo ao menos uma vez, e cada "catálogo" vem seguido do que ele cataloga.
    internal static bool CatalogoQualificado(string texto)
    {
        string[] depoisDeCadaCatalogo = [.. texto.Split("catálogo").Skip(1)];

        return depoisDeCadaCatalogo.Length > 0
            && depoisDeCadaCatalogo.All(static resto => resto.StartsWith(" de tipos de documento e de dados do candidato", StringComparison.Ordinal));
    }

    private Task<(Result<SolicitacaoDaProtecaoDto> Resposta, IEnumerable<object> Mensagens)> SolicitarAsync(
        IReadOnlyList<string> aprovadores, IReadOnlyList<string> quemSeManifesta)
    {
        TipoDocumento laudo = NovoTipo();
        _tipos.ListarPendentesPorIdAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([laudo]);
        ITitularesDaPermissao titulares = Substitute.For<ITitularesDaPermissao>();
        titulares.ListarEmailsAsync(PermissaoConfiguracao.ProtecaoDoCatalogoAprovar.Codigo, Arg.Any<CancellationToken>()).Returns(aprovadores);
        titulares.ListarEmailsAsync(PermissaoConfiguracao.ProtecaoDoCatalogoManifestar.Codigo, Arg.Any<CancellationToken>()).Returns(quemSeManifesta);
        SolicitacaoDaProtecaoDoCatalogo solicitacao = new(_tipos, _dados, Substitute.For<IAtoDaProtecaoDoCatalogoRepository>(), _unitOfWork, titulares, Relogio());

        return SolicitarAprovacaoDaProtecaoCommandHandler.Handle(
            new SolicitarAprovacaoDaProtecaoCommand([new ItemParaSolicitarDto("TIPO_DOCUMENTO", laudo.Id)]),
            solicitacao,
            VerificadorCom(PermissaoConfiguracao.TiposDocumentoManter),
            UsuarioIsabella(),
            _registro,
            CancellationToken.None);
    }
}
