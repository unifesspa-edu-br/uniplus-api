namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O que o envio do formulário de uma convocação faz com os documentos e com as pessoas do grupo: a que envio o documento
/// pertence, o que se recusa quando falta um dado e o que fica gravado de cada membro da família. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DocumentosNoEnvioDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private static readonly (string Documento, string? Pessoa)[] DocumentosDaFamilia =
        [("RG", null), ("CPF", null), ("RG_DO_MEMBRO", "mae"), ("CPF_DO_MEMBRO", "mae"), ("CERTIDAO_DO_MENOR", "filho")];

    [Fact(DisplayName = "O documento anexado em rascunho pela segunda convocação fica no envio da primeira")]
    public async Task Enviar_DocumentoDoRascunhoDaOutra_FicaNoEnvio()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_DocumentoDoRascunhoDaOutra_FicaNoEnvio));
        (Guid primeira, Guid segunda) = await ConvocarDuasVezesAsync(candidata);
        Guid arquivo = (await AnexarVerificadoAsync(candidata, segunda, DocumentoDeTodos)).Arquivo;

        await EnviarAceitoAsync(candidata, primeira, await ETagAsync(candidata, primeira));

        (await ConvocacaoDoDocumentoAsync(candidata, arquivo)).Should().Be(primeira);
        (await ArquivosDoRgNosComprovantesAsync(candidata, primeira)).Should().Equal(1);
    }

    [Theory(DisplayName = "O arquivo que ainda não vale quando a primeira envia vai para a correção e só conta no envio seguinte")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enviar_ArquivoAindaSemValer_SoContaNoEnvioSeguinte(bool confirmado)
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync($"{nameof(Enviar_ArquivoAindaSemValer_SoContaNoEnvioSeguinte)}_{confirmado}");
        (Guid primeira, Guid apresentacao, Guid atrasado) = await AnexarSemValerAsync(candidata, confirmado);

        await EnviarAceitoAsync(candidata, primeira, await ETagAsync(candidata, primeira));
        await ConferirNaCorrecaoAsync(candidata, atrasado);
        await ValerAsync(candidata, primeira, atrasado, confirmado);
        candidata.IrPara(FimDoEnvio.AddDays(-1));
        await EnviarAceitoAsync(candidata, primeira, await ETagAsync(candidata, primeira));

        (await OndeEstaAsync(candidata, atrasado)).Should().Be(((Guid?)apresentacao, false));
        (await ContarCorrecoesAsync(candidata)).Should().Be(0);
        (await ArquivosDoRgNosComprovantesAsync(candidata, primeira)).Should().Equal(1, 2);
    }

    [Theory(DisplayName = "O grupo em que basta um documento é recusado sem o anexo e com um documento que espera um dado")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enviar_GrupoAguardandoDado_Recusa(bool alternativaObrigatoria)
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture,
            MontarComGrupoQueAguardaDado($"{nameof(Enviar_GrupoAguardandoDado_Recusa)}_{alternativaObrigatoria}", alternativaObrigatoria));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid exigencia = await ExigenciaAsync(candidata, convocacao, DocumentoDaAtividade);

        (await RecusaUnicaAsync(candidata, convocacao)).Should().Be((
            $"documentos.{exigencia}",
            "uniplus.selecao.preenchimento_da_convocacao.exigencia_sem_decisao",
            "Falta documento neste grupo. Anexe 'Documento COMPROVANTE_DE_ATIVIDADE' e aguarde a verificação, "
            + "ou informe o dado que decide se 'Documento DECLARACAO_RURAL' é exigido."));
    }

    [Fact(DisplayName = "Só o arquivo verificado de um documento do grupo dispensa o outro, e retirá-lo desfaz a dispensa")]
    public async Task Abrir_GrupoAtendido_MarcaODocumentoQueSobra()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture,
            MontarComGrupoQueAguardaDado(nameof(Abrir_GrupoAtendido_MarcaODocumentoQueSobra), alternativaObrigatoria: false));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid exigencia = await ExigenciaAsync(candidata, convocacao, DocumentoDaAtividade);
        Guid arquivo = await AnexarSemVerificarAsync(candidata, convocacao, exigencia);
        (await DispensadosAsync(candidata, convocacao)).Should().BeEmpty("o arquivo em verificação ainda não atende o grupo");
        await VerificarAsync(candidata, arquivo);
        (await DispensadosAsync(candidata, convocacao)).Should().Equal(DocumentoDoTrabalhadorRural);
        await RetirarAsync(candidata, convocacao, arquivo);
        (await DispensadosAsync(candidata, convocacao)).Should().BeEmpty();
        await ConferirQueORecusadoNaoDispensaAsync(candidata, convocacao, exigencia);
        await AnexarVerificadoAsync(candidata, convocacao, DocumentoDaAtividade);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
    }

    [Fact(DisplayName = "A maioridade de cada membro da família é gravada no envio, lida de volta e mantida no reenvio")]
    public async Task Enviar_ComFamilia_GravaEReleAMaioridade()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nameof(Enviar_ComFamilia_GravaEReleAMaioridade)));
        Guid convocacao = await ConvocarAsync(candidata);
        await PrepararFamiliaAsync(candidata, convocacao);

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await MaioridadeGravadaAsync(candidata)).Should().Contain(("mae", true)).And.Contain(("filho", false));
        (await MaioridadeRelidaAsync(candidata, convocacao)).Should().Contain(("mae", true)).And.Contain(("filho", false));
    }

    [Fact(DisplayName = "Com dois documentos pedidos, a residência e o RG de Marina não bastam: falta o documento de Otávio")]
    public async Task Enviar_MinimoDeDoisComDocumentoPorPessoa_CobraCadaPessoa()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture,
            ProcessoComFamiliaNaHabilitacaoDeTeste.MontarComMinimoDeDoisDocumentos(nameof(Enviar_MinimoDeDoisComDocumentoPorPessoa_CobraCadaPessoa)));
        Guid convocacao = await ConvocarAsync(candidata);
        await PrepararSoOsDocumentosDeMarinaAsync(candidata, convocacao);
        Guid rg = await ExigenciaAsync(candidata, convocacao, "RG_DO_MEMBRO", "otavio");

        (await RecusaUnicaAsync(candidata, convocacao)).Should().Be((
            $"documentos.{rg}.otavio",
            "uniplus.selecao.inscricao.documento_obrigatorio_ausente",
            "Envie os documentos obrigatórios conforme o edital: Documento RG_DO_MEMBRO ou Documento CNH_DO_MEMBRO."));
        await AnexarVerificadoAsync(candidata, convocacao, "CNH_DO_MEMBRO", "otavio");
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
    }

    private static async Task PrepararSoOsDocumentosDeMarinaAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await GuardarFamiliaAsync(candidata, convocacao,
            Candidata, Pessoa("marina", "PAI_OU_MAE", "1975-05-12"), Pessoa("otavio", "IRMAO", "2001-08-20"));
        await AnexarVerificadoAsync(candidata, convocacao, "COMPROVANTE_DE_RESIDENCIA");
        await AnexarVerificadoAsync(candidata, convocacao, "RG_DO_MEMBRO", "marina");
    }

    private static async Task<(Guid Primeira, Guid Segunda)> ConvocarDuasVezesAsync(CandidataInscritaDeTeste candidata) =>
        ((await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0], await candidata.ConvocarNaSegundaChamadaAsync("AC"));

    // A primeira convocação tem um RG verificado, e a segunda soma a ele um arquivo pendente ou em verificação.
    private static async Task<(Guid Primeira, Guid Apresentacao, Guid Atrasado)> AnexarSemValerAsync(
        CandidataInscritaDeTeste candidata, bool confirmado)
    {
        (Guid primeira, Guid segunda) = await ConvocarDuasVezesAsync(candidata);
        Guid apresentacao = (await AnexarVerificadoAsync(candidata, primeira, DocumentoDeTodos)).Apresentacao;
        Guid exigencia = await ExigenciaAsync(candidata, segunda, DocumentoDeTodos);
        Guid atrasado = (await IniciarAsync(candidata, segunda, Pedido(exigencia, apresentacao: apresentacao))).Arquivo;
        if (confirmado)
        {
            await ConfirmarAsync(candidata, segunda, atrasado);
        }

        return (primeira, apresentacao, atrasado);
    }

    private static async Task ValerAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo, bool confirmado)
    {
        if (!confirmado)
        {
            await ConfirmarAsync(candidata, convocacao, arquivo);
        }

        await VerificarAsync(candidata, arquivo);
    }

    private static async Task ConferirNaCorrecaoAsync(CandidataInscritaDeTeste candidata, Guid arquivo)
    {
        (await OndeEstaAsync(candidata, arquivo)).Should().Be(((Guid?)null, true));
        (await ContarCorrecoesAsync(candidata)).Should().Be(1);
    }

    private static Task<(Guid? Apresentacao, bool NaCorrecao)> OndeEstaAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(async db =>
        {
            ArquivoDaApresentacao lido = await db.ArquivosDaApresentacao.AsNoTracking().SingleAsync(a => a.Id == arquivo);
            return (lido.ApresentacaoId, lido.ApresentacaoDaCorrecaoPendenteId is not null);
        });

    private static Task<Guid?> ConvocacaoDoDocumentoAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(db => (
            from enviado in db.ArquivosDaApresentacao
            join documento in db.ApresentacoesDeDocumento on enviado.ApresentacaoId equals (Guid?)documento.Id
            join preenchimento in db.PreenchimentosDoFormulario on documento.PreenchimentoId equals preenchimento.Id
            where enviado.Id == arquivo
            select preenchimento.ConvocacaoId).SingleAsync());

    private static async Task<IEnumerable<int>> ArquivosDoRgNosComprovantesAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await ComprovantesAsync(candidata, convocacao))
            .Select(static c => c.Documentos.Single(static d => d.TipoDocumentoCodigo == DocumentoDeTodos).Arquivos.Count);

    private static async Task<Guid> AnexarSemVerificarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid exigencia)
    {
        Guid arquivo = (await IniciarAsync(candidata, convocacao, Pedido(exigencia))).Arquivo;
        await ConfirmarAsync(candidata, convocacao, arquivo);
        return arquivo;
    }

    private static async Task RetirarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid arquivo)
    {
        using HttpResponseMessage retirado = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, arquivo);
        retirado.IsSuccessStatusCode.Should().BeTrue(await retirado.Content.ReadAsStringAsync());
    }

    private static async Task ConferirQueORecusadoNaoDispensaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid exigencia)
    {
        Guid recusado = await AnexarSemVerificarAsync(candidata, convocacao, exigencia);
        await RecusarAsync(candidata, recusado);
        (await DispensadosAsync(candidata, convocacao)).Should().BeEmpty("o arquivo recusado não atende o grupo");
        await RetirarAsync(candidata, convocacao, recusado);
    }

    private static Task<int> RecusarAsync(CandidataInscritaDeTeste candidata, Guid arquivoId) => candidata.ConsultarAsync(async db =>
    {
        ArquivoDaApresentacao arquivo = await db.Set<ArquivoDaApresentacao>().SingleAsync(a => a.Id == arquivoId);
        arquivo.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha).Should().BeTrue();
        return await db.SaveChangesAsync();
    });

    private static async Task<IEnumerable<string?>> DispensadosAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        Todos(await DocumentosAsync(candidata, convocacao))
            .Where(static d => d.GetProperty("dispensadoPeloGrupo").GetBoolean())
            .Select(static d => d.GetProperty("tipoDocumentoCodigo").GetString());

    private static async Task<(string?, string?, string?)> RecusaUnicaAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage recusado = await candidata.EnviarFormularioAsync(
            convocacao, Habilitacao, new { }, await ETagAsync(candidata, convocacao));
        JsonElement problema = await recusado.Content.ReadFromJsonAsync<JsonElement>();
        recusado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, problema.ToString());
        JsonElement erro = problema.GetProperty("errors").EnumerateArray().Should().ContainSingle().Which;
        return (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString(), erro.GetProperty("message").GetString());
    }

    private static async Task PrepararFamiliaAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Filho);
        foreach ((string documento, string? pessoa) in DocumentosDaFamilia)
        {
            await AnexarVerificadoAsync(candidata, convocacao, documento, pessoa);
        }
    }

    private static Task<List<(string, bool)>> MaioridadeGravadaAsync(CandidataInscritaDeTeste candidata) =>
        candidata.ConsultarAsync(async db =>
        {
            var linhas = await (
                from resposta in db.RespostasDaInscricao
                join pessoa in db.OcorrenciasDeGrupoDaInscricao on resposta.OcorrenciaId equals (Guid?)pessoa.Id
                where resposta.InscricaoId == candidata.InscricaoId && resposta.DadoCodigo == IdadeDoMembro.Maioridade
                select new { pessoa.MembroId, resposta.ValorSimOuNao }).ToListAsync();
            return linhas.ConvertAll(static l => (l.MembroId, l.ValorSimOuNao!.Value));
        });

    private async Task<List<(string, bool)>> MaioridadeRelidaAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        PreenchimentoDoCandidato lido = await escopo.ServiceProvider.GetRequiredService<IPreenchimentoDaConvocacaoRepository>()
            .ObterConteudoAsync(candidata.InscricaoId, [Habilitacao], convocacao, CancellationToken.None);
        return [.. lido.Grupos[GrupoDaFamilia]
            .Select(static p => (p.Id, p.Calculadas[IdadeDoMembro.Maioridade].Resposta.GetBoolean()))];
    }

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, nomeDoProcesso);
}
