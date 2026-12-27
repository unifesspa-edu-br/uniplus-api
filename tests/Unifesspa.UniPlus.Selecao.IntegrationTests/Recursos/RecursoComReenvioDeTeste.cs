namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed record RecursoComReenvio(Guid RecursoId, Guid ArquivoId);

/// <summary>O recurso em que a pessoa anexou de novo o documento que o parecer não aceitou, gravado pelo repositório.</summary>
internal static class RecursoComReenvioDeTeste
{
    internal static readonly string HashDoSubstituto = new('b', 64);

    /// <param name="fixture">A API e o banco de teste.</param>
    /// <param name="parecer">A banca que não aceitou o documento.</param>
    /// <param name="cadastro">O cadastro com o parecer registrado.</param>
    /// <param name="prazoEncerrado">Se o prazo do recurso já terminou.</param>
    internal static async Task<RecursoComReenvio> GravarAsync(
        CascadingFixture fixture, ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, bool prazoEncerrado = true)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        MonolitoDbContext banco = escopo.ServiceProvider.GetRequiredService<MonolitoDbContext>();
        PrazoDeRecurso prazo = await PrazoAsync(banco, parecer, prazoEncerrado);
        ItemDoParecer recusado = await RecusadoAsync(banco, cadastro);
        IRecursosApresentados recursos = escopo.ServiceProvider.GetRequiredService<IRecursosApresentados>();
        (RecursoApresentado recurso, DocumentoNoRecurso anexo) = await ApresentarAsync(banco, recursos, cadastro, prazo, recusado);

        // O reenvio se grava depois da versão, que o gatilho do banco confere.
        recursos.AdicionarReenviados([DocumentoReenviadoNoRecurso.De(
            recurso.VersaoAtual.Id, anexo, recusado.Id, parecer.Leitura.Cenario.Banca.BancaId)]);
        await banco.SaveChangesAsync();
        return new(recurso.Id, anexo.ArquivoId);
    }

    /// <summary>Grava outra versão do recurso, com um arquivo no lugar do anterior, e devolve o arquivo novo.</summary>
    internal static async Task<Guid> SubstituirArquivoAsync(
        CascadingFixture fixture, ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, RecursoComReenvio anterior)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        MonolitoDbContext banco = escopo.ServiceProvider.GetRequiredService<MonolitoDbContext>();
        IRecursosApresentados recursos = escopo.ServiceProvider.GetRequiredService<IRecursosApresentados>();
        ItemDoParecer recusado = await RecusadoAsync(banco, cadastro);
        DocumentoNoRecurso anexo = await SubstitutoAsync(banco, cadastro, recusado, anterior);
        VersaoDoRecurso versao = await AcrescentarVersaoAsync(banco, recursos, cadastro, anexo);

        recursos.AdicionarReenviados([DocumentoReenviadoNoRecurso.De(
            versao.Id, anexo, recusado.Id, parecer.Leitura.Cenario.Banca.BancaId)]);
        await banco.SaveChangesAsync();
        return anexo.ArquivoId;
    }

    private static async Task<DocumentoNoRecurso> SubstitutoAsync(
        MonolitoDbContext banco, CadastroParaParecer cadastro, ItemDoParecer recusado, RecursoComReenvio anterior)
    {
        ApresentacaoDeDocumento documento = await banco.ApresentacoesDeDocumento.SingleAsync(item => item.RecursoId == anterior.RecursoId);
        DocumentoExigido exigencia = await ExigenciaAsync(banco, recusado);
        ArquivoDaApresentacao retirado = await banco.ArquivosDaApresentacao.SingleAsync(arquivo => arquivo.Id == anterior.ArquivoId);
        retirado.Retirar(documento);
        ArquivoDaApresentacao arquivo = Verificado(documento, cadastro, exigencia, HashDoSubstituto);
        banco.ArquivosDaApresentacao.Add(arquivo);
        await banco.SaveChangesAsync();
        return new(arquivo.Id, exigencia.Id, recusado.OcorrenciaId, "Documento de teste", HashDoSubstituto);
    }

    private static async Task<VersaoDoRecurso> AcrescentarVersaoAsync(
        MonolitoDbContext banco, IRecursosApresentados recursos, CadastroParaParecer cadastro, DocumentoNoRecurso anexo)
    {
        IQueryable<RecursoApresentado> daInscricao = banco.RecursosApresentados.Where(item => item.InscricaoId == cadastro.InscricaoId);
        PrazoDeRecurso prazo = await banco.PrazosDeRecurso.AsNoTracking()
            .SingleAsync(gravado => daInscricao.Any(item => item.PrazoDeRecursoId == gravado.Id));
        RecursoApresentado recurso = (await recursos.ObterAsync(cadastro.InscricaoId, prazo.Id))!;
        string numero = await NumeroAsync(banco, cadastro);
        VersaoDoRecurso versao = recurso.Alterar(
            prazo, numero, Envio(anexo, recurso.DecisoesAtuais()), prazo.InicioDaContagem.AddMinutes(2)).Value!;
        await recursos.AcrescentarVersaoAsync(recurso, versao);
        await banco.SaveChangesAsync();
        return versao;
    }

    private static Task<DocumentoExigido> ExigenciaAsync(MonolitoDbContext banco, ItemDoParecer recusado) =>
        banco.Set<DocumentoExigido>().AsNoTracking().SingleAsync(documento => documento.Id == recusado.ExigenciaId);

    private static Task<string> NumeroAsync(MonolitoDbContext banco, CadastroParaParecer cadastro) =>
        banco.Inscricoes.Where(inscricao => inscricao.Id == cadastro.InscricaoId)
            .Select(static inscricao => inscricao.NumeroInscricao!).SingleAsync();

    private static async Task<(RecursoApresentado Recurso, DocumentoNoRecurso Anexo)> ApresentarAsync(MonolitoDbContext banco,
        IRecursosApresentados recursos, CadastroParaParecer cadastro, PrazoDeRecurso prazo, ItemDoParecer recusado)
    {
        DocumentoExigido exigencia = await ExigenciaAsync(banco, recusado);
        Guid recursoId = Guid.CreateVersion7();
        Guid preenchimento = Guid.CreateVersion7();
        ArquivoDaApresentacao arquivo = Arquivo(recursoId, cadastro, preenchimento, exigencia, banco);
        DocumentoNoRecurso anexo = new(arquivo.Id, exigencia.Id, recusado.OcorrenciaId, "Documento de teste", new string('a', 64));
        RecursoApresentado recurso = await NovoAsync(banco, cadastro, prazo, anexo, recursoId);
        await recursos.AdicionarAsync(recurso);
        banco.PreenchimentosDoFormulario.Add(Preenchimento(preenchimento, recurso.Id, cadastro, prazo));
        await banco.SaveChangesAsync();
        return (recurso, anexo);
    }

    private static Task<ItemDoParecer> RecusadoAsync(MonolitoDbContext banco, CadastroParaParecer cadastro)
    {
        IQueryable<ParecerDaBanca> pareceres = banco.PareceresDaBanca.Where(parecer => parecer.AvaliacaoId == cadastro.AvaliacaoId);

        return banco.ItensDoParecer.AsNoTracking().SingleAsync(item => pareceres.Any(parecer => parecer.Id == item.ParecerId));
    }

    private static async Task<RecursoApresentado> NovoAsync(
        MonolitoDbContext banco, CadastroParaParecer cadastro, PrazoDeRecurso prazo, DocumentoNoRecurso anexo, Guid recursoId)
    {
        string numero = await NumeroAsync(banco, cadastro);

        // O identificador é o que a apresentação e o preenchimento do recurso já guardam.
        return RecursoApresentado.Apresentar(prazo, new(cadastro.InscricaoId, numero, cadastro.ComprovanteId), Envio(anexo, Decisoes()),
            prazo.InicioDaContagem.AddMinutes(1), recursoId).Value!;
    }

    private static IReadOnlyList<DecisaoContestada> Decisoes() =>
        [DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null)];

    private static EnvioDoRecurso Envio(DocumentoNoRecurso anexo, IReadOnlyList<DecisaoContestada> decisoes) => new(
        decisoes,
        ConteudoDoRecurso.Criar(
            new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["JUSTIFICATIVA"] = JsonSerializer.SerializeToElement("Anexo de novo o documento que não foi aceito."),
            },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), [])
            .ComDocumentos([anexo]));

    private static ArquivoDaApresentacao Arquivo(
        Guid recursoId, CadastroParaParecer cadastro, Guid preenchimento, DocumentoExigido exigencia, MonolitoDbContext banco)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.DoRecurso(
            recursoId, cadastro.InscricaoId, preenchimento, exigencia, pessoa: null);
        ArquivoDaApresentacao arquivo = Verificado(documento, cadastro, exigencia, new string('a', 64));
        banco.ApresentacoesDeDocumento.Add(documento);
        banco.ArquivosDaApresentacao.Add(arquivo);
        return arquivo;
    }

    private static ArquivoDaApresentacao Verificado(
        ApresentacaoDeDocumento documento, CadastroParaParecer cadastro, DocumentoExigido exigencia, string hash)
    {
        RelogioFixo relogio = new(DateTimeOffset.UtcNow.AddDays(-2));
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id),
            cadastro.InscricaoId, exigencia, "application/pdf", 1024, relogio, TimeSpan.FromMinutes(15)).Value!;

        if (!arquivo.Confirmar("\"etag\"", relogio).IsSuccess || !arquivo.RegistrarVerificado(1024, hash, FormatoPermitido.Pdf))
        {
            throw new InvalidOperationException("O arquivo de teste não ficou verificado.");
        }

        // Como na conclusão do recurso: só o arquivo que já constou dele pode ser retirado.
        arquivo.ApresentarNoRecurso(relogio.GetUtcNow());
        return arquivo;
    }

    private static PreenchimentoDoFormularioRecord Preenchimento(
        Guid id, Guid recursoId, CadastroParaParecer cadastro, PrazoDeRecurso prazo) => new()
        {
            Id = id,
            InscricaoId = cadastro.InscricaoId,
            RecursoId = recursoId,
            PrazoDeRecursoId = prazo.Id,
            FormularioCodigo = "RECURSO",
            FaseChave = "fase",
            VersaoConfiguracaoId = prazo.VersaoConfiguracaoId,
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
            CreatedAt = prazo.InicioDaContagem,
            UpdatedAt = prazo.InicioDaContagem,
        };

    private static async Task<PrazoDeRecurso> PrazoAsync(MonolitoDbContext banco, ParecerPelaRotaDeTeste parecer, bool encerrado)
    {
        Guid processo = parecer.Leitura.Cenario.ProcessoId;
        IQueryable<PrazoDeRecurso> prazos = banco.PrazosDeRecurso.AsNoTracking();

        // Os recursos de um processo cabem no mesmo prazo.
        return await prazos.FirstOrDefaultAsync(gravado => gravado.ProcessoSeletivoId == processo)
            ?? await NovoPrazoAsync(banco, processo, parecer.Leitura.Cenario.Designacoes.VersaoId, encerrado);
    }

    private static async Task<PrazoDeRecurso> NovoPrazoAsync(MonolitoDbContext banco, Guid processo, Guid versao, bool encerrado)
    {
        Guid prazo = Guid.CreateVersion7();
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(-3);
        DateTimeOffset fim = DateTimeOffset.UtcNow.AddDays(encerrado ? -1 : 2);
        Guid ato = await AtoAsync(banco, processo);
        await banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.prazos_de_recurso
                (id, processo_seletivo_id, ato_id, versao_configuracao_id, inicio_da_admissao, inicio_da_contagem, fim_exclusivo)
            VALUES ({prazo}, {processo}, {ato}, {versao}, {inicio}, {inicio}, {fim})
            """);

        return await banco.PrazosDeRecurso.AsNoTracking().SingleAsync(gravado => gravado.Id == prazo);
    }

    private static async Task<Guid> AtoAsync(MonolitoDbContext banco, Guid processo)
    {
        Guid ato = Guid.CreateVersion7();
        await banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.atos_do_processo
                (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
                 identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo,
                 documento_principal_id, created_at)
            SELECT {ato}, {processo}, 'RESULTADO', 'Resultado', 'Responsável', current_date, now(), 'uni', 'processo', id, now()
            FROM selecao.documentos_a_publicar WHERE processo_seletivo_id = {processo} LIMIT 1
            """);
        return ato;
    }
}
