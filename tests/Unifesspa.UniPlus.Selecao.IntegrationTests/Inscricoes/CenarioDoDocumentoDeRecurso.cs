namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma inscrição em rascunho com um documento dela e um documento de recurso, este com um arquivo ligado e outro já
/// retirado.
/// </summary>
internal sealed class CenarioDoDocumentoDeRecurso(CenarioDeInscricaoPublicada cenario)
{
    public const string FormularioDoRecurso = "RECURSO_RESULTADO";
    public static readonly string HashDaInscricao = new('a', 64);
    public static readonly string HashDoRecurso = new('b', 64);

    private static readonly DocumentoExigido Exigencia = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
        Guid.CreateVersion7(), "LAUDO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal)).Construir();

    private static TimeProvider Relogio => CenarioDeInscricaoPublicada.DentroDoPeriodo;

    public async Task<Gravado> GravarAsync(string nome)
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nome);
        Guid inscricaoId = await SalvarRascunhoAsync(processo);
        await using UniPlusDbContext db = cenario.CriarDbContext();
        PreenchimentoDoFormularioRecord preenchimento = await db.PreenchimentosDoFormulario.AsNoTracking()
            .SingleAsync(p => p.InscricaoId == inscricaoId);
        return await GravarDocumentosAsync(db, processo.Id, preenchimento);
    }

    private async Task<Guid> SalvarRascunhoAsync(ProcessoSeletivo processo)
    {
        await using UniPlusDbContext db = cenario.CriarDbContext();
        (_, InscricaoDto inscricao) = await cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement>());
        Result<InscricaoDto> rascunho = await cenario.SalvarAsync(db, processo.Id, pedido, inscricao.ETag);
        rascunho.IsSuccess.Should().BeTrue(rascunho.Error?.Message);
        return inscricao.Id;
    }

    private static async Task<Gravado> GravarDocumentosAsync(UniPlusDbContext db, Guid processoId, PreenchimentoDoFormularioRecord preenchimento)
    {
        DocumentoComArquivo daInscricao = Acrescentar(db, preenchimento, recurso: null, HashDaInscricao);
        (DocumentoComArquivo recurso, ArquivoDaApresentacao retirado) = await AcrescentarRecursoAsync(db, processoId, preenchimento);
        return new(processoId, preenchimento.InscricaoId, preenchimento, daInscricao, recurso, retirado);
    }

    /// <summary>
    /// Grava, na inscrição dona do preenchimento, um documento de recurso com um arquivo ligado e outro já retirado. O preenchimento do
    /// recurso fica na mesma situação do informado, para que só o recurso os diferencie.
    /// </summary>
    internal static async Task<(DocumentoComArquivo DoRecurso, ArquivoDaApresentacao Retirado)> AcrescentarRecursoAsync(
        UniPlusDbContext db, Guid processoId, PreenchimentoDoFormularioRecord daInscricao)
    {
        PreenchimentoDoFormularioRecord preenchimento = PreenchimentoDoRecurso(daInscricao, await PrazoDeRecursoNoBanco.AcrescentarAsync(db, processoId));
        db.PreenchimentosDoFormulario.Add(preenchimento);
        DocumentoComArquivo doRecurso = Acrescentar(db, preenchimento, preenchimento.RecursoId, HashDoRecurso);
        ArquivoDaApresentacao retirado = AcrescentarRetirado(db, doRecurso.Documento);
        await db.SaveChangesAsync();
        return (doRecurso, retirado);
    }

    private static PreenchimentoDoFormularioRecord PreenchimentoDoRecurso(PreenchimentoDoFormularioRecord daInscricao, Guid prazoId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = daInscricao.InscricaoId,
        FormularioCodigo = FormularioDoRecurso,
        FaseChave = daInscricao.FaseChave,
        VersaoConfiguracaoId = daInscricao.VersaoConfiguracaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = daInscricao.Situacao,
        EnviadoEm = daInscricao.EnviadoEm,
        RecursoId = Guid.CreateVersion7(),
        PrazoDeRecursoId = prazoId,
        CreatedAt = daInscricao.CreatedAt,
    };

    private static DocumentoComArquivo Acrescentar(UniPlusDbContext db, PreenchimentoDoFormularioRecord preenchimento, Guid? recurso, string hash)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(preenchimento.InscricaoId, preenchimento.Id, Exigencia, grupoCodigo: null, membroId: null).Value!;
        db.ApresentacoesDeDocumento.Add(documento);
        db.Entry(documento).Property(static d => d.RecursoId).CurrentValue = recurso;
        ArquivoDaApresentacao arquivo = ArquivoVerificado(documento, hash);
        db.ArquivosDaApresentacao.Add(arquivo);
        return new(documento, arquivo);
    }

    private static ArquivoDaApresentacao AcrescentarRetirado(UniPlusDbContext db, ApresentacaoDeDocumento documento)
    {
        ArquivoDaApresentacao arquivo = ArquivoVerificado(documento, HashDoRecurso);
        arquivo.ApresentarNoFimDoPrazo(Relogio.GetUtcNow());
        arquivo.Retirar(documento);
        db.ArquivosDaApresentacao.Add(arquivo);
        return arquivo;
    }

    private static ArquivoDaApresentacao ArquivoVerificado(ApresentacaoDeDocumento documento, string hash)
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id),
            documento.InscricaoId, Exigencia, "application/pdf", 1024, Relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", Relogio).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, hash, FormatoPermitido.Pdf).Should().BeTrue();
        return arquivo;
    }

    internal sealed record DocumentoComArquivo(ApresentacaoDeDocumento Documento, ArquivoDaApresentacao Arquivo);

    internal sealed record Gravado(
        Guid ProcessoId, Guid InscricaoId, PreenchimentoDoFormularioRecord Preenchimento,
        DocumentoComArquivo DaInscricao, DocumentoComArquivo DoRecurso, ArquivoDaApresentacao RetiradoDoRecurso);
}
