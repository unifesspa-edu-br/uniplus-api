namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>O que a situação do arquivo apresentado mostra quando o reenvio da convocação o troca ou o retira (ADR-0141). Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SituacaoDoArquivoTrocadoNaConvocacaoTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset SegundoEnvio = new(2026, 2, 6, 12, 0, 0, TimeSpan.Zero);

    private static readonly (string Documento, string? Pessoa)[] DocumentosDaFamilia =
        [("RG", null), ("CPF", null), ("RG_DO_MEMBRO", "mae"), ("CPF_DO_MEMBRO", "mae"), ("RG_DO_MEMBRO", "irmao"), ("CPF_DO_MEMBRO", "irmao")];

    [Fact(DisplayName = "Trocar o arquivo apresentado na convocação deixa o anterior substituído, como no histórico")]
    public async Task Enviar_ArquivoTrocado_DeixaOAnteriorSubstituido()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, nameof(Enviar_ArquivoTrocado_DeixaOAnteriorSubstituido));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid antigo = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await MarcarApresentadoAsync(candidata, SegundoEnvio, antigo);
        candidata.IrPara(SegundoEnvio);
        Guid novo = await TrocarAsync(candidata, convocacao, antigo, DocumentoDeTodos);

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await SituacaoAsync(candidata, antigo)).Should().Be(SituacaoDoArquivoDoCandidato.Substituido);
        (await HistoricoDosDocumentosAsync(candidata)).Select(static h => (h.ArquivoId, h.Operacao)).Should().BeEquivalentTo(
            [(antigo, OperacaoDoHistoricoDoDocumento.Enviado), (antigo, OperacaoDoHistoricoDoDocumento.Substituido), (novo, OperacaoDoHistoricoDoDocumento.Enviado)]);
    }

    [Fact(DisplayName = "Trocar o documento da mãe deixa o dela substituído, e o do irmão segue verificado e ligado ao documento")]
    public async Task Enviar_ArquivoDaMaeTrocado_SoODaMaeFicaSubstituido()
    {
        await using CandidataInscritaDeTeste candidata = await CriarComFamiliaAsync(nameof(Enviar_ArquivoDaMaeTrocado_SoODaMaeFicaSubstituido));
        (Guid convocacao, Dictionary<(string, string?), Guid> arquivos) = await PrepararFamiliaAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await MarcarApresentadoAsync(candidata, SegundoEnvio, arquivos.Values.ToArray());
        candidata.IrPara(SegundoEnvio);
        await TrocarAsync(candidata, convocacao, arquivos[("RG_DO_MEMBRO", "mae")], "RG_DO_MEMBRO", "mae");

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await SituacaoAsync(candidata, arquivos[("RG_DO_MEMBRO", "mae")])).Should().Be(SituacaoDoArquivoDoCandidato.Substituido);
        ArquivoDaApresentacao doIrmao = await ArquivoAsync(candidata, arquivos[("RG_DO_MEMBRO", "irmao")]);
        doIrmao.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        doIrmao.ApresentacaoId.Should().NotBeNull();
    }

    [Fact(DisplayName = "Trocar o documento da mãe e retirar o irmão no mesmo envio deixa o dela substituído e o dele retirado")]
    public async Task Enviar_ArquivoDaMaeTrocadoEIrmaoRetirado_SeparaSubstituidoDeRetirado()
    {
        await using CandidataInscritaDeTeste candidata = await CriarComFamiliaAsync(nameof(Enviar_ArquivoDaMaeTrocadoEIrmaoRetirado_SeparaSubstituidoDeRetirado));
        (Guid convocacao, Dictionary<(string, string?), Guid> arquivos) = await PrepararFamiliaAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await MarcarApresentadoAsync(candidata, SegundoEnvio, arquivos.Values.ToArray());
        candidata.IrPara(SegundoEnvio);
        await TrocarAsync(candidata, convocacao, arquivos[("RG_DO_MEMBRO", "mae")], "RG_DO_MEMBRO", "mae");

        await EnviarComFamiliaAsync(candidata, convocacao, Candidata, Mae);

        (await SituacaoAsync(candidata, arquivos[("RG_DO_MEMBRO", "mae")])).Should().Be(SituacaoDoArquivoDoCandidato.Substituido);
        (await SituacaoAsync(candidata, arquivos[("RG_DO_MEMBRO", "irmao")])).Should().Be(SituacaoDoArquivoDoCandidato.Retirado);
    }

    private Task<CandidataInscritaDeTeste> CriarComFamiliaAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso));

    private static async Task<(Guid Convocacao, Dictionary<(string, string?), Guid> Arquivos)> PrepararFamiliaAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Irmao);
        Dictionary<(string, string?), Guid> arquivos = [];
        foreach ((string documento, string? pessoa) in DocumentosDaFamilia)
            arquivos[(documento, pessoa)] = (await AnexarVerificadoAsync(candidata, convocacao, documento, pessoa)).Arquivo;
        return (convocacao, arquivos);
    }

    private static async Task EnviarComFamiliaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, params object[] familia)
    {
        object corpo = new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = familia } };
        using HttpResponseMessage enviado = await candidata.EnviarFormularioAsync(
            convocacao, Habilitacao, corpo, await ETagAsync(candidata, convocacao));
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
    }

    private static Task<int> MarcarApresentadoAsync(CandidataInscritaDeTeste candidata, DateTimeOffset fim, params Guid[] arquivos) =>
        candidata.ConsultarAsync(async db =>
        {
            foreach (Guid id in arquivos)
                (await db.Set<ArquivoDaApresentacao>().SingleAsync(a => a.Id == id)).ApresentarNoFimDoPrazo(fim);
            return await db.SaveChangesAsync();
        });

    private static Task<SituacaoDoArquivoDoCandidato> SituacaoAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(db => db.Set<ArquivoDaApresentacao>().AsNoTracking()
            .Where(a => a.Id == arquivo).Select(static a => a.Situacao).SingleAsync());

    private static Task<ArquivoDaApresentacao> ArquivoAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(db => db.Set<ArquivoDaApresentacao>().AsNoTracking().SingleAsync(a => a.Id == arquivo));

    private static Task<List<HistoricoDoDocumento>> HistoricoDosDocumentosAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Set<HistoricoDoDocumento>().AsNoTracking()
            .Where(h => h.InscricaoId == candidata.InscricaoId && h.FaseChave == FaseDaChamada).ToListAsync());
}
