namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>Os CPFs que a candidata informa para a família no formulário da convocação, no comprovante dele. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CpfDaFamiliaNoComprovanteDaConvocacaoTests(CascadingFixture fixture)
{
    private static readonly Cpf DaMae = PersonasDeTeste.KevinCarvalho;
    private static readonly Cpf DoIrmao = PersonasDeTeste.ErickIsaacRamos;

    private static readonly (string Documento, string? Pessoa)[] DocumentosDaFamilia =
        [("RG", null), ("CPF", null), ("RG_DO_MEMBRO", "mae"), ("CPF_DO_MEMBRO", "mae"), ("RG_DO_MEMBRO", "irmao"), ("CPF_DO_MEMBRO", "irmao")];

    [Fact(DisplayName = "O comprovante da convocação mostra à candidata o CPF de cada familiar na pessoa certa e não o dela no grupo")]
    public async Task Obter_FamiliaComCpf_CadaCpfNaPessoaCerta()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture,
            ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nameof(Obter_FamiliaComCpf_CadaCpfNaPessoaCerta), perguntaOCpfDosMembros: true));
        Guid convocacao = await ConvocarAsync(candidata);
        await PrepararFamiliaAsync(candidata, convocacao);

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        ConferirCpfDeCadaPessoa(await ComprovanteAsync(candidata, convocacao));
        ComprovanteInscricao gravado = (await ComprovantesAsync(candidata, convocacao)).Should().ContainSingle().Subject;
        JsonSerializer.Serialize(gravado.Grupos).Should().NotContainAny(DaMae.Valor, DoIrmao.Valor, PersonasDeTeste.FernandaDrumond.Valor);
    }

    private static async Task PrepararFamiliaAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await GuardarFamiliaAsync(candidata, convocacao,
            ComCpf("eu", CandidatoComoMembro.ProprioCandidato, "2000-01-01", PersonasDeTeste.FernandaDrumond),
            ComCpf("mae", "PAI_OU_MAE", "1975-05-12", DaMae),
            ComCpf("irmao", "IRMAO", "1998-08-20", DoIrmao));
        foreach ((string documento, string? pessoa) in DocumentosDaFamilia)
        {
            await AnexarVerificadoAsync(candidata, convocacao, documento, pessoa);
        }
    }

    private static object ComCpf(string id, string parentesco, string nascimento, Cpf cpf) => new
    {
        id,
        respostas = new Dictionary<string, string>
        {
            [ProcessoComFamiliaNaHabilitacaoDeTeste.Parentesco] = parentesco,
            [IdadeDoMembro.Nascimento] = nascimento,
            [ProcessoComFamiliaNaHabilitacaoDeTeste.CpfDoMembroDaFamilia] = cpf.Valor,
        },
    };

    private static async Task<JsonElement> ComprovanteAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage lido = await candidata.ComprovanteAsync(convocacao, Habilitacao, 1);
        JsonElement corpo = await lido.Content.ReadFromJsonAsync<JsonElement>();
        lido.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }

    private static void ConferirCpfDeCadaPessoa(JsonElement comprovante) =>
        comprovante.GetProperty("formulario").GetProperty("secoes").EnumerateArray()
            .SelectMany(static s => s.GetProperty("grupos").EnumerateArray())
            .SelectMany(static g => g.GetProperty("ocorrencias").EnumerateArray())
            .Select(static o => (o.GetProperty("id").GetString(), CpfDaOcorrencia(o)))
            .Should().Equal(("eu", null), ("mae", DaMae.Formatado), ("irmao", DoIrmao.Formatado));

    private static string? CpfDaOcorrencia(JsonElement ocorrencia) => ocorrencia.GetProperty("itens").EnumerateArray()
        .Where(static i => i.GetProperty("rotulo").GetString() == "CPF")
        .Select(static i => i.GetProperty("valor").GetString())
        .SingleOrDefault();
}
