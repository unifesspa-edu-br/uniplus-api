namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ArquivoDeExigenciaQueDeixouDeSeAplicarTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact(DisplayName = "Enviar sem a condição da exigência conserva o documento e o arquivo verificado sem agendar sua exclusão")]
    public async Task Enviar_ExigenciaDeixaDeSeAplicar_ConservaDocumentoEArquivo()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (ProcessoSeletivo processo, DocumentoExigido exigencia) = ProcessoComExigenciaCondicional();
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoDto rascunho = (await _cenario.SalvarAsync(db, processo.Id, Pedido(processo, true), inscricao.ETag)).Value!;
        ArquivoDaApresentacao arquivo = await GravarArquivoAsync(db, inscricao.Id, exigencia);
        (await _cenario.EnviarAsync(db, processo.Id, Pedido(processo, false), rascunho.ETag, "00000710", documentos: new DocumentoDaInscricaoRepository(db))).IsSuccess.Should().BeTrue();
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        (await leitura.ApresentacoesDeDocumento.AnyAsync(d => d.Id == arquivo.ApresentacaoId)).Should().BeTrue();
        (await leitura.ArquivosDaApresentacao.AnyAsync(a => a.Id == arquivo.Id && a.Situacao == SituacaoDoArquivoDoCandidato.Verificado)).Should().BeTrue();
        (await leitura.ArquivosAApagar.AnyAsync(a => a.ObjectKey == arquivo.ChaveDefinitivaPrevista)).Should().BeFalse();
    }

    private static (ProcessoSeletivo, DocumentoExigido) ProcessoComExigenciaCondicional()
    {
        DadoColetado pergunta = DadoColetadoDeTeste.Coletando("DECLARA_RENDA", 1).ComRotulo("Você declara renda?")
            .ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(ArquivoDeExigenciaQueDeixouDeSeAplicarTests), camposAdicionais: [pergunta]);
        DocumentoExigido exigencia = ExigenciaDeRenda(processo.CronogramaFases.Single().Id);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
        return (processo, exigencia);
    }

    private static DocumentoExigido ExigenciaDeRenda(Guid fase) => DocumentoExigido.Criar(
        ChaveLocal.Criar("exigencia_renda").Value!,
        new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COMPROVANTE_RENDA", "Comprovante de renda", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
            new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, "DECLARA_RENDA", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]),
            new IndeferimentoDoDocumento(true, null, [DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]),
            RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!), null)).Value!;

    private static InscricaoRequest Pedido(ProcessoSeletivo processo, bool declaraRenda) =>
        PedidoDeEnvio(processo, new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["DECLARA_RENDA"] = JsonSerializer.SerializeToElement(declaraRenda) });

    private static async Task<ArquivoDaApresentacao> GravarArquivoAsync(UniPlusDbContext db, Guid inscricaoId, DocumentoExigido exigencia)
    {
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricaoId).Select(p => p.Id).SingleAsync();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimento, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), inscricaoId, exigencia, "application/pdf", 1024, DentroDoPeriodo, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", DentroDoPeriodo).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        db.ApresentacoesDeDocumento.Add(documento);
        db.ArquivosDaApresentacao.Add(arquivo);
        await db.SaveChangesAsync();
        return arquivo;
    }
}
