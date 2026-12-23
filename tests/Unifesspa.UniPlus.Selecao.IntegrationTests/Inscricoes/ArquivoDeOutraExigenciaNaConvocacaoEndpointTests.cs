namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O envio do formulário da convocação quando uma exigência usa o arquivo enviado em outra: um arquivo só atende às duas
/// finalidades (UNI-REQ-0665). Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ArquivoDeOutraExigenciaNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private static readonly object MembroComRenda = new
    {
        id = "pessoa-1",
        respostas = new Dictionary<string, string> { ["RENDA_DO_MEMBRO"] = "1000" },
    };

    [Fact(DisplayName = "O arquivo anexado na exigência indicada vale para a que o usa, e o envio é aceito")]
    public async Task Enviar_ArquivoUsadoPorDuasExigencias_AceitaComUmArquivoSo()
    {
        ProcessoSeletivo processo = MontarComArquivoUsadoDuasVezes(nameof(Enviar_ArquivoUsadoPorDuasExigencias_AceitaComUmArquivoSo));
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        Guid convocacao = await ConvocarComFamiliaAsync(candidata);
        await AnexarNaIndicadaAsync(candidata, convocacao, processo);

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await ComprovantesAsync(candidata, convocacao)).Should().ContainSingle().Which.Documentos
            .Select(static d => d.Arquivos.Should().ContainSingle().Which.HashSha256)
            .Should().Equal(new string('a', 64), new string('a', 64));
    }

    [Fact(DisplayName = "Sem o arquivo, ou com ele em verificação, sai uma recusa só, na exigência que o recebe")]
    public async Task Enviar_SemArquivoVerificado_RecusaUmaVezNaQueRecebe()
    {
        ProcessoSeletivo processo = MontarComArquivoUsadoDuasVezes(nameof(Enviar_SemArquivoVerificado_RecusaUmaVezNaQueRecebe));
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        Guid convocacao = await ConvocarComFamiliaAsync(candidata);
        string campo = $"documentos.{QueRecebe(processo)}";

        await ConferirEnvioRecusadoAsync(candidata, convocacao, (campo, "uniplus.selecao.inscricao.documento_obrigatorio_ausente"));
        (Guid arquivo, _) = await IniciarAsync(candidata, convocacao, Pedido(QueRecebe(processo)));
        await ConfirmarAsync(candidata, convocacao, arquivo);

        await ConferirEnvioRecusadoAsync(candidata, convocacao, (campo, "uniplus.selecao.inscricao.documento_obrigatorio_em_verificacao"));
    }

    [Fact(DisplayName = "A exigência que usa o arquivo de outra não recebe envio, e nada é gravado")]
    public async Task Iniciar_PelaQueUsaOArquivoDeOutra_Recusa()
    {
        ProcessoSeletivo processo = MontarComArquivoUsadoDuasVezes(nameof(Iniciar_PelaQueUsaOArquivoDeOutra_Recusa));
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        Guid convocacao = await ConvocarComFamiliaAsync(candidata);

        await ConferirRecusasAsync(
            candidata.IniciarEnvioAsync(convocacao, Habilitacao, Pedido(QueUsa(processo))), HttpStatusCode.UnprocessableEntity,
            ("exigenciaId", "uniplus.selecao.documento_da_inscricao.exigencia_usa_arquivo_de_outra"));

        (await ContarApresentacoesAsync(candidata)).Should().Be(0);
    }

    [Fact(DisplayName = "A leitura diz de onde vem o arquivo e não oferece envio na exigência que o usa")]
    public async Task Abrir_ComArquivoDeOutra_ApontaAQueRecebe()
    {
        ProcessoSeletivo processo = MontarComArquivoUsadoDuasVezes(nameof(Abrir_ComArquivoDeOutra_ApontaAQueRecebe));
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        Guid convocacao = await ConvocarComFamiliaAsync(candidata);
        await AnexarNaIndicadaAsync(candidata, convocacao, processo);

        JsonElement[] documentos = [.. Todos(await DocumentosAsync(candidata, convocacao))];

        Resumo(documentos, QueRecebe(processo)).Should().Be(((Guid?)null, true, 1, "SATISFEITA"));
        Resumo(documentos, QueUsa(processo)).Should().Be(((Guid?)QueRecebe(processo), false, 0, "SATISFEITA"));
    }

    [Fact(DisplayName = "Retirar o arquivo antes do envio deixa pendentes as duas finalidades")]
    public async Task Remover_ArquivoUsadoPorDuas_DeixaAsDuasPendentes()
    {
        ProcessoSeletivo processo = MontarComArquivoUsadoDuasVezes(nameof(Remover_ArquivoUsadoPorDuas_DeixaAsDuasPendentes));
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        Guid convocacao = await ConvocarComFamiliaAsync(candidata);
        Guid arquivo = await AnexarNaIndicadaAsync(candidata, convocacao, processo);

        using HttpResponseMessage removido = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, arquivo);
        removido.IsSuccessStatusCode.Should().BeTrue(await removido.Content.ReadAsStringAsync());
        JsonElement[] documentos = [.. Todos(await DocumentosAsync(candidata, convocacao))];

        Resumo(documentos, QueRecebe(processo)).Should().Be(((Guid?)null, true, 0, "PENDENTE"));
        Resumo(documentos, QueUsa(processo)).Should().Be(((Guid?)QueRecebe(processo), false, 0, "PENDENTE"));
    }

    [Fact(DisplayName = "Na ampla concorrência a finalidade condicionada não aparece, e o comprovante traz só a que recebe")]
    public async Task Enviar_NaAmplaConcorrencia_NaoCitaAQueUsa()
    {
        ProcessoSeletivo processo = MontarComArquivoUsadoDuasVezes(nameof(Enviar_NaAmplaConcorrencia_NaoCitaAQueUsa));
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        await AnexarNaIndicadaAsync(candidata, convocacao, processo);

        Todos(await DocumentosAsync(candidata, convocacao)).Should().ContainSingle();
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await ComprovantesAsync(candidata, convocacao)).Should().ContainSingle().Which.Documentos
            .Should().ContainSingle().Which.ExigenciaId.Should().Be(QueRecebe(processo));
    }

    private static Guid QueRecebe(ProcessoSeletivo processo) =>
        processo.DocumentosExigidos.Single(static d => d.ExigenciaDeEnvioChave is null).Id;

    private static Guid QueUsa(ProcessoSeletivo processo) =>
        processo.DocumentosExigidos.Single(static d => d.ExigenciaDeEnvioChave is not null).Id;

    private static (Guid? DeOnde, bool RecebeEnvio, int Arquivos, string Situacao) Resumo(JsonElement[] documentos, Guid exigencia)
    {
        JsonElement documento = documentos.Single(d => d.GetProperty("exigenciaId").GetGuid() == exigencia);
        JsonElement deOnde = documento.GetProperty("exigenciaDeEnvioId");
        return (deOnde.ValueKind == JsonValueKind.Null ? null : deOnde.GetGuid(),
            documento.GetProperty("acoes").GetProperty("podeEnviarArquivo").GetBoolean(),
            documento.GetProperty("arquivos").GetArrayLength(),
            documento.GetProperty("situacao").GetProperty("codigo").GetString()!);
    }

    private static async Task<Guid> ConvocarComFamiliaAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, MembroComRenda);
        return convocacao;
    }

    private static async Task ConferirEnvioRecusadoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, (string?, string) esperada) =>
        await ConferirRecusasAsync(
            candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, await ETagAsync(candidata, convocacao)),
            HttpStatusCode.UnprocessableEntity, esperada);

    private static async Task<Guid> AnexarNaIndicadaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, ProcessoSeletivo processo)
    {
        (Guid arquivo, _) = await IniciarAsync(candidata, convocacao, Pedido(QueRecebe(processo)));
        await ConfirmarAsync(candidata, convocacao, arquivo);
        await VerificarAsync(candidata, arquivo);
        return arquivo;
    }
}
