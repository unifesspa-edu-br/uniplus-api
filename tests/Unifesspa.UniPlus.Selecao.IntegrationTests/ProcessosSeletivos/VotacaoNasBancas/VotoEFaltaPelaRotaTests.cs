namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

/// <summary>Quem tem falta não recebe voto, e o voto deixa de valer quando o cadastro é devolvido.</summary>
[Collection(CascadingCollection.Name)]
public sealed class VotoEFaltaPelaRotaTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Quem tem falta não recebe voto, e a consulta da votação não revela a falta")]
    public async Task Votar_PessoaComFalta_RecusaSemAConsultaRevelar()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        JsonElement antesDaFalta = await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Integrante, cadastro);
        await banca.RegistrarFaltaNoBancoAsync(cadastro);

        JsonElement consulta = await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Integrante, cadastro);
        using HttpResponseMessage voto = await banca.VotarAsync(
            banca.Integrante, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Integrante, cadastro));

        JsonElement.DeepEquals(consulta, antesDaFalta).Should().BeTrue();
        consulta.GetRawText().Should().NotContain("falta_registrada");
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(voto, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.falta_registrada");
        (await banca.VotosAsync(cadastro)).Should().Be(0);
    }

    [Fact(DisplayName = "O voto de cadastro com parecer vale até a devolução, e o da votação seguinte volta a valer")]
    public async Task Devolver_CadastroComParecer_OVotoDeixaDeValer()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.DecidirAsync(cadastro);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(banca.Presidencia, cadastro, await VersaoAsync(banca, cadastro));
        parecer.StatusCode.Should().Be(HttpStatusCode.Created, await parecer.Content.ReadAsStringAsync());
        (await banca.HaVotoVigenteAsync(cadastro)).Should().BeTrue();

        using HttpResponseMessage devolucao = await banca.DevolverAsync(banca.Presidencia, cadastro, await VersaoAsync(banca, cadastro));

        devolucao.StatusCode.Should().Be(HttpStatusCode.Created, await devolucao.Content.ReadAsStringAsync());
        (await banca.HaVotoVigenteAsync(cadastro)).Should().BeFalse();
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro, numero: 2);
        (await banca.HaVotoVigenteAsync(cadastro)).Should().BeTrue();
    }

    private static Task<string> VersaoAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro) =>
        VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro);
}
