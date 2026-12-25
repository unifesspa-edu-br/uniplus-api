namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static ArquivosDoCadastroDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AcessoAoArquivoDaAvaliacaoEndpointTests(CascadingFixture fixture)
{
    private const string Tipo = "acesso-arquivo-da-avaliacao";
    private const string ArquivoNaoEncontrado = "uniplus.selecao.documento_da_inscricao.arquivo_nao_encontrado";

    [Fact(DisplayName = "O arquivo do cadastro abre com o rótulo como nome, sem o nome do documento nem o resumo do conteúdo, e o acesso fica registrado")]
    public async Task Abrir_ArquivoDoCadastro_EmiteOEnderecoERegistraOAcesso()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarAsync(fixture);
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        ArquivoDaApresentacao arquivo = cadastro.Arquivos.Single();

        JsonElement acesso = await cenario.Leitura.CorpoAsync(Caminho(cadastro.CadastroId, arquivo.Id), Tipo);

        LeituraPelaRotaDeTeste.Campos(acesso).Should().BeEquivalentTo("url", "expiraEm");
        acesso.GetProperty("expiraEm").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow.AddSeconds(300), TimeSpan.FromMinutes(1));
        Uri.UnescapeDataString(acesso.GetProperty("url").GetString()!).Should().Contain("filename*=UTF-8''Arquivo%201.pdf")
            .And.NotContain("Laudo").And.NotContain(arquivo.HashSha256![..8]);
        RegistroDecisaoAcesso abertura = AberturasRegistradas(cenario).Should().ContainSingle().Subject;
        (abertura.Permitido, abertura.ResourceId, abertura.Permissao).Should().Be((true, (Guid?)arquivo.Id, PermissaoSelecao.AvaliacoesAvaliar.Codigo));
    }

    [Fact(DisplayName = "O arquivo que a pessoa enviou no formulário da convocação aparece no cadastro e abre, e o acesso fica registrado")]
    public async Task Abrir_ArquivoEnviadoNaConvocacao_EmiteOEnderecoERegistraOAcesso()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarComLaudoNaConvocacaoAsync(fixture);
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        Guid arquivo = cadastro.Arquivos.Single().Id;

        JsonElement laudo = (await ItensAsync(cenario, cadastro)).Should().ContainSingle().Subject;
        string endereco = await EnderecoAsync(cenario, Caminho(cadastro.CadastroId, arquivo));

        laudo.GetProperty("formularioCodigo").GetString().Should().Be(FormulariosDoProcessoDeTeste.Habilitacao);
        laudo.GetProperty("envio").GetProperty("enviadoEm").GetDateTimeOffset().Should().Be(EnvioNaConvocacao);
        laudo.GetProperty("arquivos").EnumerateArray().Should().ContainSingle().Which.GetProperty("arquivoId").GetGuid().Should().Be(arquivo);
        endereco.Should().NotBeEmpty();
        RegistroDecisaoAcesso abertura = AberturasRegistradas(cenario).Should().ContainSingle().Subject;
        (abertura.Permitido, abertura.ResourceId, abertura.Permissao).Should().Be((true, (Guid?)arquivo, PermissaoSelecao.AvaliacoesAvaliar.Codigo));
    }

    [Fact(DisplayName = "Todos os arquivos que o cadastro mostra abrem")]
    public async Task Abrir_CadaArquivoQueOCadastroMostra_Responde200()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarAsync(fixture);
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync(),
            SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.Verificado);

        JsonElement aberto = await cenario.Leitura.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.CadastroId), "cadastro-da-banca-aberto");
        Guid[] mostrados = [.. aberto.GetProperty("itens").EnumerateArray().Single().GetProperty("arquivos").EnumerateArray()
            .Select(static arquivo => arquivo.GetProperty("arquivoId").GetGuid())];

        mostrados.Should().Equal(cadastro.Arquivos.Select(static arquivo => arquivo.Id));
        foreach (Guid arquivo in mostrados)
        {
            (await cenario.Leitura.CorpoAsync(Caminho(cadastro.CadastroId, arquivo), Tipo)).TryGetProperty("url", out _).Should().BeTrue();
        }
    }

    [Fact(DisplayName = "O arquivo que não existe e o de outra inscrição recebem a mesma recusa, sem registro de abertura")]
    public async Task Abrir_ArquivoInexistenteOuDeOutraInscricao_RespondeOMesmoSemRegistrar()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarAsync(fixture);
        DesignacaoNaBanca pessoa = await cenario.Leitura.HabilitarAsync();
        CadastroComArquivos cadastro = await cenario.NovoAsync(pessoa, SituacaoDoArquivoDoCandidato.Verificado);
        CadastroComArquivos outro = await cenario.NovoAsync(pessoa, SituacaoDoArquivoDoCandidato.Verificado);

        string inexistente = await RecusaAsync(cenario, cadastro.CadastroId, Guid.NewGuid(), ArquivoNaoEncontrado);
        string deOutra = await RecusaAsync(cenario, cadastro.CadastroId, outro.Arquivos.Single().Id, ArquivoNaoEncontrado);

        deOutra.Should().Be(inexistente);
        AberturasRegistradas(cenario).Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo ainda em verificação recebe a recusa do inexistente")]
    public async Task Abrir_ArquivoEmVerificacao_RespondeComoInexistente()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarAsync(fixture);
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync(),
            SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.EmVerificacao);

        await RecusaAsync(cenario, cadastro.CadastroId, cadastro.Arquivos[1].Id, ArquivoNaoEncontrado);
    }

    [Fact(DisplayName = "O arquivo que não consta do comprovante não aparece no cadastro nem abre")]
    public async Task Abrir_ArquivoForaDoComprovante_RespondeComoInexistente()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarAsync(fixture);
        CadastroComArquivos cadastro = await cenario.NovoForaDoComprovanteAsync(await cenario.Leitura.HabilitarAsync());

        JsonElement laudo = (await ItensAsync(cenario, cadastro)).Should().ContainSingle().Subject;
        string inexistente = await RecusaAsync(cenario, cadastro.CadastroId, Guid.NewGuid(), ArquivoNaoEncontrado);
        string foraDoComprovante = await RecusaAsync(cenario, cadastro.CadastroId, cadastro.Arquivos.Single().Id, ArquivoNaoEncontrado);

        laudo.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("NAO_ENTREGUE");
        foraDoComprovante.Should().Be(inexistente);
    }

    [Fact(DisplayName = "O arquivo do cadastro de outra pessoa não abre para quem só avalia, e abre para quem conduz")]
    public async Task Abrir_CadastroDeOutraPessoa_SoQuemConduzAbre()
    {
        await using ArquivosDoCadastroDeTeste avaliacao = await CriarAsync(fixture);
        await avaliacao.Leitura.HabilitarAsync();
        CadastroComArquivos deOutra = await avaliacao.NovoAsync(await avaliacao.Leitura.DesignarOutraAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        await using ArquivosDoCadastroDeTeste conducao = await CriarAsync(fixture);
        await conducao.Leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);
        CadastroComArquivos conduzido = await conducao.NovoAsync(await conducao.Leitura.DesignarOutraAsync(), SituacaoDoArquivoDoCandidato.Verificado);

        await RecusaAsync(avaliacao, deOutra.CadastroId, deOutra.Arquivos.Single().Id, "uniplus.selecao.avaliacao.nao_encontrada");
        (await conducao.Leitura.CorpoAsync(Caminho(conduzido.CadastroId, conduzido.Arquivos.Single().Id), Tipo))
            .TryGetProperty("url", out _).Should().BeTrue();
        AberturasRegistradas(avaliacao).Should().BeEmpty();
    }

    [Fact(DisplayName = "A forma pedida decide a disposição do endereço, e o código não publicado é recusado como valor inválido")]
    public async Task Abrir_ComAForma_EmiteParaVerOuRecusaOCodigo()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarAsync(fixture);
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        string caminho = Caminho(cadastro.CadastroId, cadastro.Arquivos.Single().Id);

        (await EnderecoAsync(cenario, $"{caminho}?forma=PARA_VER")).Should().Contain("response-content-disposition=inline");
        (await EnderecoAsync(cenario, caminho)).Should().Contain("response-content-disposition=attachment");
        using HttpResponseMessage recusa = await cenario.Leitura.ObterAsync($"{caminho}?forma=ParaVer");
        recusa.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(recusa)).GetProperty("code").GetString().Should().Be("uniplus.requisicao.valor_invalido");
    }

    [Fact(DisplayName = "Com as três etapas ligadas à pré-análise, a análise documental mostra e abre o laudo só para conferir, e a heteroidentificação não")]
    public async Task Abrir_LaudoDaBiopsicossocial_SoAAnaliseDocumentalAbre()
    {
        await using ArquivosDoCadastroDeTeste analise = await CriarComPreAnaliseAsync(fixture, TipoDeBanca.AnaliseDocumental);
        CadastroComArquivos daAnalise = await analise.NovoAsync(await analise.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        await using ArquivosDoCadastroDeTeste outra = await CriarComPreAnaliseAsync(fixture, TipoDeBanca.Heteroidentificacao);
        CadastroComArquivos daOutra = await outra.NovoAsync(await outra.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);

        JsonElement laudo = (await ItensAsync(analise, daAnalise)).Single();
        (laudo.GetProperty("soParaConferir").GetBoolean(), laudo.TryGetProperty("itemId", out _)).Should().Be((true, false));
        (await EnderecoAsync(analise, Caminho(daAnalise.CadastroId, daAnalise.Arquivos.Single().Id))).Should().NotBeEmpty();
        AberturasRegistradas(analise).Should().ContainSingle().Which.ResourceId.Should().Be(daAnalise.Arquivos.Single().Id);

        (await ItensAsync(outra, daOutra)).Should().BeEmpty();
        await RecusaAsync(outra, daOutra.CadastroId, daOutra.Arquivos.Single().Id, ArquivoNaoEncontrado);
        AberturasRegistradas(outra).Should().BeEmpty();
    }

    private static async Task<JsonElement[]> ItensAsync(ArquivosDoCadastroDeTeste cenario, CadastroComArquivos cadastro) =>
        [.. (await cenario.Leitura.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.CadastroId), "cadastro-da-banca-aberto"))
            .GetProperty("itens").EnumerateArray()];

    private static async Task<string> EnderecoAsync(ArquivosDoCadastroDeTeste cenario, string caminho) =>
        (await cenario.Leitura.CorpoAsync(caminho, Tipo)).GetProperty("url").GetString()!;

    /// <returns>O texto da recusa, para comparar com o de outra.</returns>
    private static async Task<string> RecusaAsync(ArquivosDoCadastroDeTeste cenario, Guid cadastro, Guid arquivo, string codigo)
    {
        using HttpResponseMessage resposta = await cenario.Leitura.ObterAsync(Caminho(cadastro, arquivo));
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo.ToString());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
        return $"{corpo.GetProperty("title").GetString()} {corpo.GetProperty("detail").GetString()}";
    }

    private RegistroDecisaoAcesso[] AberturasRegistradas(ArquivosDoCadastroDeTeste cenario) =>
        [.. new DecisoesDeAcessoRegistradas(fixture).DoAtor(cenario.Leitura.Pessoa.Conta)
            .Where(static registro => registro.ResourceTipo == ResourceTiposSelecao.DocumentoDaInscricao)];
}
