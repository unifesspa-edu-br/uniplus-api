namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dublês das dependências dos handlers que congelam (Publicar e Retificar) que quase
/// nenhum teste quer descrever: o processo no repositório, o documento do edital confirmado, o catálogo de tipos
/// de ato, o usuário autenticado e o canonicalizador que devolve um snapshot vazio.
/// </summary>
internal static class DublesDoCongelamentoDeTeste
{
    public static DocumentoAPublicar AnexoConfirmado(Guid processoId, string nome)
    {
        FakeTimeProvider relogio = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.AnexoDoEdital, nome, TiposDeMidiaDeArquivo.Pdf, relogio, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), relogio).IsSuccess.Should().BeTrue();

        return documento;
    }

    public static ISnapshotPublicacaoCanonicalizer CanonicalizerSubstituto(Action<EntradaCanonicalizacao>? captura = null, string versao = "1.1")
    {
        ISnapshotPublicacaoCanonicalizer canonicalizer = Substitute.For<ISnapshotPublicacaoCanonicalizer>();
        canonicalizer.Canonicalizar(Arg.Do<EntradaCanonicalizacao>(e => captura?.Invoke(e)))
            .Returns(new SnapshotCanonico(EnvelopeProjetavelDeTeste.Bytes, versao, "canonical-json/sha256@v1"));
        return canonicalizer;
    }

    public static IProcessoSeletivoRepository RepositorioDoProcesso(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        repositorio.ObterParaRetificacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return repositorio;
    }

    public static IDocumentoAPublicarRepository RepositorioDeDocumento(Guid processoSeletivoId, params DocumentoAPublicar[] anexos)
    {
        DocumentoAPublicar documento = DocumentoConfirmado(processoSeletivoId);

        IDocumentoAPublicarRepository repositorio = Substitute.For<IDocumentoAPublicarRepository>();
        repositorio.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(documento);
        repositorio.ListarDoProcessoAsync(processoSeletivoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(anexos);
        repositorio.ListarAnexosNaoPublicadosAsync(processoSeletivoId, Arg.Any<CancellationToken>()).Returns(anexos);
        return repositorio;
    }

    public static ITipoAtoPublicadoReader TipoDeAtoReader()
    {
        ITipoAtoPublicadoReader reader = Substitute.For<ITipoAtoPublicadoReader>();
        reader.ObterVigenteAsync("EDITAL_ABERTURA", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView(
                Codigo: "EDITAL_ABERTURA",
                Nome: "Edital de abertura",
                CongelaConfiguracao: true,
                UnicoPorObjeto: false,
                EfeitoIrreversivel: false,
                EhResultado: false));
        return reader.ComQualquerTipoDeclarado();
    }

    public static IUserContext UsuarioAutenticado()
    {
        IUserContext contexto = Substitute.For<IUserContext>();
        contexto.UserId.Returns("user-conta-1");
        return contexto;
    }

    public static DocumentoAPublicar DocumentoConfirmado(Guid processoSeletivoId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoSeletivoId, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, ProcessoSeletivoConformeBuilder.HashFixo, TimeProvider.System).IsSuccess.Should().BeTrue();
        return documento;
    }


    public static IDocumentoAPublicarRepository RepositorioDoDocumento(DocumentoAPublicar documento)
    {
        IDocumentoAPublicarRepository repositorio = Substitute.For<IDocumentoAPublicarRepository>();
        repositorio.ObterPorIdAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        return repositorio;
    }

}
