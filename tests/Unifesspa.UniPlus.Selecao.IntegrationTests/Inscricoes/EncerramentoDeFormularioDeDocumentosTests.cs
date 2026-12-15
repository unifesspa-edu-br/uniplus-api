namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
[Trait("Category", "Integration")]
public sealed class EncerramentoDeFormularioDeDocumentosTests(InscricaoDbFixture fixture)
{
    private const string Formulario = "DOCUMENTOS";
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Enviar_FormularioSoDeDocumentos_EncerraEApresentaArquivo()
    {
        (ProcessoSeletivo processo, DocumentoExigido exigencia) = CriarProcesso();
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        (Guid preenchimentoId, Guid arquivoId) = await GravarDocumentoAsync(db, inscricao.Id, exigencia);
        Result<ReciboDaInscricaoDto> enviado = await _cenario.EnviarAsync(db, processo.Id,
            CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement>(StringComparer.Ordinal)),
            inscricao.ETag, "00000801", documentos: new DocumentoDaInscricaoRepository(db));
        enviado.IsSuccess.Should().BeTrue(enviado.Error?.Message);
        await using (UniPlusDbContext leitura = fixture.CreateDbContext())
            (await leitura.PreenchimentosDoFormulario.SingleAsync(p => p.Id == preenchimentoId)).Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        await EncerrarAsync(preenchimentoId);
        await using UniPlusDbContext resultado = fixture.CreateDbContext();
        (await resultado.PreenchimentosDoFormulario.SingleAsync(p => p.Id == preenchimentoId)).PrazoEncerradoNoFim.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
        (await resultado.ArquivosDaApresentacao.SingleAsync(a => a.Id == arquivoId)).ApresentadoEm.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
    }

    private static (ProcessoSeletivo, DocumentoExigido) CriarProcesso()
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(EncerramentoDeFormularioDeDocumentosTests));
        Guid fase = processo.CronogramaFases.Single(f => f.ColetaInscricao).Id;
        processo.DefinirFormularioSemConjuntoBasico(Formulario, fase, obrigatorio: true);
        DocumentoExigido exigencia = DocumentoExigido.Criar(ChaveLocal.Criar("exigencia_laudo").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(Formulario)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(false, null, []),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!), null)).Value!;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
        return (processo, exigencia);
    }

    private static async Task<(Guid, Guid)> GravarDocumentoAsync(UniPlusDbContext db, Guid inscricaoId, DocumentoExigido exigencia)
    {
        PreenchimentoDoFormularioRecord preenchimento = await db.PreenchimentosDoFormulario
            .SingleAsync(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == Formulario && p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null);
        ArquivoDaApresentacao arquivo = CriarArquivo(db, inscricaoId, preenchimento.Id, exigencia);
        await db.SaveChangesAsync();
        return (preenchimento.Id, arquivo.Id);
    }

    private static ArquivoDaApresentacao CriarArquivo(UniPlusDbContext db, Guid inscricaoId, Guid preenchimentoId, DocumentoExigido exigencia)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimentoId, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), inscricaoId, exigencia,
            "application/pdf", 1024, CenarioDeInscricaoPublicada.DentroDoPeriodo, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", CenarioDeInscricaoPublicada.DentroDoPeriodo).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        db.ApresentacoesDeDocumento.Add(documento);
        db.ArquivosDaApresentacao.Add(arquivo);
        return arquivo;
    }

    private async Task EncerrarAsync(Guid preenchimentoId)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        FakeTimeProvider relogio = new(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        EncerrarPrazoDoPreenchimentoCommandHandler handler = new(new EncerramentoDoPrazoRepository(db),
            RepositoriosDaInscricaoDeTeste.Inscricoes(db, fixture, relogio: relogio), db, relogio,
            new PrazoDoFormularioResolver(processos, CenarioDeInscricaoPublicada.RegistroCodecs));
        await handler.Handle(new EncerrarPrazoDoPreenchimentoCommand(preenchimentoId, CenarioDoEncerramentoDoPrazo.Fim), CancellationToken.None);
    }
}
