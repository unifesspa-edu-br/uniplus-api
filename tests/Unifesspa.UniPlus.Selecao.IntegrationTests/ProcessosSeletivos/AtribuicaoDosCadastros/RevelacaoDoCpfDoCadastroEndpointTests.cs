namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A banca pede o CPF completo da pessoa candidata do cadastro: só quem abre o cadastro e pode revelar o recebe, sem que a resposta se
/// guarde, e cada decisão fica registrada sem o número.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class RevelacaoDoCpfDoCadastroEndpointTests(CascadingFixture fixture)
{
    private const string CampoNaoEncontrado = "uniplus.selecao.inscricao.campo_nao_encontrado";
    private const string TipoDoCadastro = "cadastro-da-banca-aberto";
    private static readonly string[] CamposDaRecusa = ["type", "title", "detail", "code"];

    [Theory(DisplayName = "Quem avalia o cadastro e pode revelar recebe o CPF completo, sem cache, e a concessão fica registrada sem o número")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    [InlineData(TipoDeBanca.AnaliseDocumental)]
    public async Task Revelar_ComAPermissao_DevolveOCpfERegistra(TipoDeBanca banca)
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarComPreAnaliseAsync(fixture, banca);
        CadastroComArquivos cadastro = await NovoAsync(cenario, await HabilitarAsync(cenario.Leitura, podeRevelar: true));

        using HttpResponseMessage resposta = await RevelarAsync(cenario.Leitura, cadastro.CadastroId);

        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.cpf-revelado-pela-banca.v1+json");
        LeituraPelaRotaDeTeste.Campos(corpo).Should().BeEquivalentTo("dadoCodigo", "valor");
        corpo.GetProperty("dadoCodigo").GetString().Should().Be("CPF");
        corpo.GetProperty("valor").GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Formatado);
        ConferirRegistro(cenario.Leitura, cadastro, permitido: true);
    }

    [Fact(DisplayName = "As permissões do perfil «Análise dos convocados» bastam para quem conduz a banca revelar o CPF")]
    public async Task Revelar_ComOPerfilDaInstalacao_DevolveOCpf()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        await cenario.Leitura.Pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo("Análise dos convocados"));
        await cenario.Leitura.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);
        CadastroComArquivos cadastro = await NovoAsync(cenario, await cenario.Leitura.DesignarOutraAsync());

        using HttpResponseMessage resposta = await RevelarAsync(cenario.Leitura, cadastro.CadastroId);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, "a presidência abre os cadastros de toda a banca");
    }

    [Fact(DisplayName = "Quem avalia o cadastro e não pode revelar recebe a recusa do campo inexistente, e a recusa fica registrada")]
    public async Task Revelar_SemAPermissao_404ERegistraARecusa()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        CadastroComArquivos cadastro = await NovoAsync(cenario, await HabilitarAsync(cenario.Leitura, podeRevelar: false));

        await ConferirCampoNaoEncontradoAsync(cenario.Leitura, cadastro);

        ConferirRegistro(cenario.Leitura, cadastro, permitido: false);
    }

    [Fact(DisplayName = "O CPF que a pessoa não informou responde como o campo inexistente, com a permissão concedida registrada")]
    public async Task Revelar_CpfNaoInformado_404()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        CadastroComArquivos cadastro = await cenario.NovoAsync(
            await HabilitarAsync(cenario.Leitura, podeRevelar: true), SituacaoDoArquivoDoCandidato.Verificado);

        await ConferirCampoNaoEncontradoAsync(cenario.Leitura, cadastro);

        ConferirRegistro(cenario.Leitura, cadastro, permitido: true);
    }

    [Fact(DisplayName = "O cadastro de outra pessoa, o de outra banca e o inexistente recebem a mesma recusa da consulta, sem decidir a revelação")]
    public async Task Revelar_CadastroQueNaoAbre_MesmaRecusaDaConsulta()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        await HabilitarAsync(cenario.Leitura, podeRevelar: true);
        CadastroComArquivos deOutraPessoa = await NovoAsync(cenario, await cenario.Leitura.DesignarOutraAsync());
        AvaliacaoDaConvocacao deOutraBanca = await EncaminhamentosDeTeste.GravarUmAsync(cenario.Leitura.Cenario.Designacoes);

        await ConferirMesmaRecusaDaConsultaAsync(cenario.Leitura, deOutraPessoa.CadastroId);
        await ConferirMesmaRecusaDaConsultaAsync(cenario.Leitura, deOutraBanca.Id);
        await ConferirMesmaRecusaDaConsultaAsync(cenario.Leitura, Guid.CreateVersion7());
    }

    [Fact(DisplayName = "Sem designação em exercício na banca, a permissão de revelar não basta: a recusa é a da consulta")]
    public async Task Revelar_SemDesignacao_MesmaRecusaDaConsulta()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        await ConcederAsync(cenario.Leitura, podeRevelar: true);
        CadastroComArquivos cadastro = await NovoAsync(cenario, await cenario.Leitura.DesignarOutraAsync());

        await ConferirMesmaRecusaDaConsultaAsync(cenario.Leitura, cadastro.CadastroId);
    }

    [Fact(DisplayName = "Quem tem inscrição no processo recebe o impedimento, e não o CPF")]
    public async Task Revelar_PessoaInscritaNoProcesso_403()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        CadastroComArquivos cadastro = await NovoAsync(cenario, await HabilitarAsync(cenario.Leitura, podeRevelar: true));
        await cenario.Leitura.InscreverPessoaAsync();

        using HttpResponseMessage resposta = await RevelarAsync(cenario.Leitura, cadastro.CadastroId);

        await ConferirRecusaSemCpfAsync(resposta, HttpStatusCode.Forbidden, "uniplus.auth.impedido_por_inscricao_no_processo");
    }

    [Fact(DisplayName = "Se o acesso não pode ser registrado, a resposta é 503, sem o CPF")]
    public async Task Revelar_RegistroNaoGravado_503()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        CadastroComArquivos cadastro = await NovoAsync(cenario, await HabilitarAsync(cenario.Leitura, podeRevelar: true));
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(
            static builder => builder.ConfigureTestServices(static services => services.RecusarRegistroDeInscricao()));
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(Rota(cenario.Leitura, cadastro.CadastroId), UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, cenario.Leitura.Pessoa.Conta);

        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await ConferirSemCpfAsync(resposta);
    }

    [Theory(DisplayName = "O cadastro aberto na banca que não recebe o CPF diz se a pessoa pode revelá-lo, sem registrar decisão de revelar")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Abrir_BancaQueNaoRecebeOCpf_DizSePodeRevelar(bool podeRevelar)
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarNaHeteroidentificacaoAsync();
        CadastroComArquivos cadastro = await NovoAsync(cenario, await HabilitarAsync(cenario.Leitura, podeRevelar));

        JsonElement aberto = await cenario.Leitura.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.CadastroId), TipoDoCadastro);

        aberto.GetProperty("podeRevelarCpf").GetBoolean().Should().Be(podeRevelar);
        DecisoesDeRevelar(cenario.Leitura).Should().BeEmpty();
    }

    private Task<ArquivosDoCadastroDeTeste> CriarNaHeteroidentificacaoAsync() =>
        ArquivosDoCadastroDeTeste.CriarComPreAnaliseAsync(fixture, TipoDeBanca.Heteroidentificacao);

    // Só as permissões da banca: nenhuma sobre a consulta das inscrições nem sobre o identificador mascarado.
    private static async Task<DesignacaoNaBanca> HabilitarAsync(LeituraPelaRotaDeTeste leitura, bool podeRevelar)
    {
        await ConcederAsync(leitura, podeRevelar);
        return await leitura.Pessoa.DesignarAsync();
    }

    private static Task ConcederAsync(LeituraPelaRotaDeTeste leitura, bool podeRevelar)
    {
        string[] daBanca = [PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConsultar.Codigo];
        return leitura.Pessoa.ConcederAsync(podeRevelar ? [.. daBanca, PermissaoSelecao.DadosIdentificadoresRevelar.Codigo] : daBanca);
    }

    private static async Task<CadastroComArquivos> NovoAsync(ArquivosDoCadastroDeTeste cenario, DesignacaoNaBanca com)
    {
        CadastroComArquivos cadastro = await cenario.NovoAsync(com, SituacaoDoArquivoDoCandidato.Verificado);
        await cenario.IdentificarAsync(cadastro);
        return cadastro;
    }

    private static string Rota(LeituraPelaRotaDeTeste leitura, Guid cadastro) =>
        leitura.Rota($"{LeituraPelaRotaDeTeste.Cadastro(cadastro)}/cpf/revelacao");

    private static Task<HttpResponseMessage> RevelarAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro) =>
        leitura.Pessoa.EnviarAsync(Rota(leitura, cadastro), corpo: null, comChave: false);

    private static async Task ConferirCampoNaoEncontradoAsync(LeituraPelaRotaDeTeste leitura, CadastroComArquivos cadastro)
    {
        using HttpResponseMessage resposta = await RevelarAsync(leitura, cadastro.CadastroId);
        await ConferirRecusaSemCpfAsync(resposta, HttpStatusCode.NotFound, CampoNaoEncontrado);
    }

    private static async Task ConferirRecusaSemCpfAsync(HttpResponseMessage resposta, HttpStatusCode situacao, string codigo)
    {
        resposta.StatusCode.Should().Be(situacao);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be(codigo);
        await ConferirSemCpfAsync(resposta);
    }

    private static async Task ConferirSemCpfAsync(HttpResponseMessage resposta) => (await resposta.Content.ReadAsStringAsync()).Should()
        .NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain(PersonasDeTeste.FernandaDrumond.Formatado);

    private async Task ConferirMesmaRecusaDaConsultaAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        using HttpResponseMessage revelacao = await RevelarAsync(leitura, cadastro);
        using HttpResponseMessage consulta = await leitura.ObterAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro));

        revelacao.StatusCode.Should().Be(HttpStatusCode.NotFound).And.Be(consulta.StatusCode);
        (await TextoDaRecusaAsync(revelacao)).Should().Equal(await TextoDaRecusaAsync(consulta));
        await ConferirSemCpfAsync(revelacao);
        DecisoesDeRevelar(leitura).Should().BeEmpty();
    }

    private static async Task<string?[]> TextoDaRecusaAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        return [.. CamposDaRecusa.Select(campo => corpo.GetProperty(campo).GetString())];
    }

    private RegistroDecisaoAcesso[] DecisoesDeRevelar(LeituraPelaRotaDeTeste leitura)
    {
        string revelar = PermissaoSelecao.DadosIdentificadoresRevelar.Codigo;
        return [.. new DecisoesDeAcessoRegistradas(fixture).DoAtor(leitura.Pessoa.Conta).Where(registro => registro.Permissao == revelar)];
    }

    private void ConferirRegistro(LeituraPelaRotaDeTeste leitura, CadastroComArquivos cadastro, bool permitido)
    {
        RegistroDecisaoAcesso registro = DecisoesDeRevelar(leitura).Should().ContainSingle().Subject;
        registro.Permitido.Should().Be(permitido);
        registro.DadoCodigo.Should().Be("CPF");
        registro.InscricaoId.Should().Be(cadastro.InscricaoId);
        JsonSerializer.Serialize(registro).Should()
            .NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain(PersonasDeTeste.FernandaDrumond.Formatado);
    }
}
