namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosDaInscricao;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Confere quais documentos têm arquivos verificados.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ConciliacaoDosDocumentosIntegrationTests : IClassFixture<InscricaoDbFixture>
{
    private readonly InscricaoDbFixture _db;
    private Guid _preenchimentoId;

    public ConciliacaoDosDocumentosIntegrationTests(InscricaoDbFixture db) => _db = db;

    [Fact(DisplayName = "Só a apresentação com ao menos um arquivo verificado conta; o arquivo em verificação não atende a exigência")]
    public async Task ApresentacoesVerificadas_IgnoraEmVerificacaoEPendente()
    {
        (UniPlusDbContext context, Guid inscricaoId, DocumentoExigido laudo) = await InscricaoComLaudoAsync();
        DocumentoDaInscricaoRepository repositorio = new(context);
        ApresentacaoDeDocumento confirmada = await ApresentacaoComArquivosAsync(repositorio, inscricaoId, laudo, confirmados: 1);
        await AdicionarArquivosAsync(repositorio, confirmada, inscricaoId, laudo, 0);
        await AdicionarArquivosAsync(repositorio, confirmada, inscricaoId, laudo, 1, verificar: false);
        await context.SaveChangesAsync();

        ArquivosDaInscricao arquivos = await new DocumentosEnviadosDaInscricao(repositorio, CenarioDeInscricaoPublicada.CorrecoesSemPendencia(), CenarioDeInscricaoPublicada.PermissaoParaAlterarArquivos(ProcessoSeletivoRepositoryDeTeste.Criar(context))).CarregarAsync(inscricaoId, null, CancellationToken.None);

        arquivos.ApresentacoesVerificadas().Should().ContainSingle()
            .Which.Value.Should().ContainSingle().Which.Id.Should().Be(confirmada.Id);
    }

    private async Task<(UniPlusDbContext Context, Guid InscricaoId, DocumentoExigido Laudo)> InscricaoComLaudoAsync()
    {
        UniPlusDbContext context = _db.CreateDbContext();
        InscricaoRepository inscricoes = RepositoriosDaInscricaoDeTeste.Inscricoes(context, _db);
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await inscricoes.AdicionarAsync(inscricao);
        await context.SaveChangesAsync();
        _preenchimentoId = context.PreenchimentosDoFormulario.Local.Single(p => p.InscricaoId == inscricao.Id).Id;
        await context.SaveChangesAsync();
        return (context, inscricao.Id, NovoLaudo());
    }

    private static DocumentoExigido NovoLaudo() => DocumentoExigido.Criar(
            Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("exigencia_laudo").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(Guid.CreateVersion7(), null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
                new IndeferimentoDoDocumento(true, null, []),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!),
                null)).Value!;

    private async Task<ApresentacaoDeDocumento> ApresentacaoComArquivosAsync(
        DocumentoDaInscricaoRepository repositorio, Guid inscricaoId, DocumentoExigido laudo, int confirmados, bool verificar = true)
    {
        Guid preenchimentoId = _preenchimentoId;
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimentoId, laudo, null, null).Value!;
        await repositorio.AdicionarApresentacaoAsync(apresentacao);
        await AdicionarArquivosAsync(repositorio, apresentacao, inscricaoId, laudo, confirmados, verificar);
        return apresentacao;
    }

    private static async Task AdicionarArquivosAsync(DocumentoDaInscricaoRepository repositorio, ApresentacaoDeDocumento apresentacao,
        Guid inscricaoId, DocumentoExigido laudo, int confirmados, bool verificar = true)
    {
        for (int i = 0; i < Math.Max(confirmados, 1); i++)
        {
            ArquivoDaApresentacao arquivo = CriarArquivo(apresentacao, inscricaoId, laudo, i < confirmados, verificar);
            await repositorio.AdicionarArquivoAsync(arquivo);
        }

    }
    private static ArquivoDaApresentacao CriarArquivo(
        ApresentacaoDeDocumento apresentacao, Guid inscricaoId, DocumentoExigido laudo, bool confirmar, bool verificar)
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
                DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricaoId, laudo, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        if (confirmar)
        {
            arquivo.Confirmar("\"etag\"", TimeProvider.System);
            if (verificar)
            {
                arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
            }
        }

        return arquivo;
    }
}
