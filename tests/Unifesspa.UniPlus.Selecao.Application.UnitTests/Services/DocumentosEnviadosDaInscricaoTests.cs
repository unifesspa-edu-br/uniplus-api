namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DocumentosEnviadosDaInscricaoTests
{
    private static readonly Guid InscricaoId = Guid.CreateVersion7();

    [Fact(DisplayName = "O comprovante nunca traz o arquivo em verificação, e a exigência obrigatória nessa situação espera o resultado")]
    public async Task ArquivoEmVerificacao_NaoEVerificadoNemAtendeAExigencia()
    {
        DocumentoExigido laudo = Exigencia();
        Cenario cenario = Cenario.Com(laudo, ocorrencia: null, verificado: false);

        ArquivosDaInscricao arquivos = await Carregar(cenario);

        arquivos.Verificados().Should().BeEmpty();
        arquivos.ApresentacoesVerificadas().Should().BeEmpty();
        arquivos.EmVerificacao()
            .Should().ContainSingle().Which.Should().Be((laudo.Id, (string?)null));
    }

    [Fact]
    public async Task Carregar_ArquivoSemDocumentoCorrespondente_NaoEntraNosDocumentosEnviados()
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(Guid.NewGuid()), InscricaoId, Exigencia(), "application/pdf", 1024, new RelogioFixo(DateTimeOffset.UnixEpoch), TimeSpan.FromMinutes(15)).Value!;
        IDocumentoDaInscricaoRepository repositorio = Substitute.For<IDocumentoDaInscricaoRepository>();
        repositorio.ListarArquivosDaInscricaoAsync(InscricaoId, Arg.Any<CancellationToken>()).Returns([arquivo]);
        ArquivosDaInscricao arquivos = await new DocumentosEnviadosDaInscricao(repositorio, NSubstitute.Substitute.For<Unifesspa.UniPlus.Selecao.Domain.Interfaces.ICorrecaoPendenteRepository>(), new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()).CarregarAsync(InscricaoId, null, CancellationToken.None);
        arquivos.Arquivos.Should().BeEmpty();
        arquivos.Verificados().Should().BeEmpty();
        arquivos.EmVerificacao().Should().BeEmpty();
    }

    private static Task<ArquivosDaInscricao> Carregar(Cenario cenario) =>
        new DocumentosEnviadosDaInscricao(cenario.Repositorio, NSubstitute.Substitute.For<Unifesspa.UniPlus.Selecao.Domain.Interfaces.ICorrecaoPendenteRepository>(), new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()).CarregarAsync(InscricaoId, null, CancellationToken.None);

    private static DocumentoExigido Exigencia() =>
        DocumentoExigidoDeTeste.Novo()
            .ComTipo("LAUDO", "Laudo", "CAT")
            .Criar().Value!;

    private sealed record Cenario(IDocumentoDaInscricaoRepository Repositorio, ArquivoDaApresentacao Arquivo)
    {
        public static Cenario Com(DocumentoExigido exigencia, string? ocorrencia, bool verificado = true)
        {
            ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(InscricaoId, Guid.NewGuid(), exigencia, ocorrencia is null ? null : "FAMILIA", ocorrencia).Value!;
            ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
                DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), InscricaoId, exigencia, "application/pdf", 1024, new RelogioFixo(DateTimeOffset.UnixEpoch), TimeSpan.FromMinutes(15)).Value!;
            arquivo.Confirmar("\"etag\"", new RelogioFixo(DateTimeOffset.UnixEpoch));
            if (verificado)
            {
                arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
            }

            IDocumentoDaInscricaoRepository repositorio = Substitute.For<IDocumentoDaInscricaoRepository>();
            repositorio.ListarApresentacoesDaInscricaoAsync(InscricaoId, Arg.Any<CancellationToken>()).Returns([apresentacao]);
            repositorio.ListarArquivosDaInscricaoAsync(InscricaoId, Arg.Any<CancellationToken>()).Returns([arquivo]);
            return new Cenario(repositorio, arquivo);
        }
    }
}
