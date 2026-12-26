namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using static GeracaoDoDocumentoDoResultadoTests;

public sealed class FalhasDaGeracaoDoDocumentoTests
{
    private const string DadosDePessoa = "Pessoa Fictícia 101, inscrição 00000101, nota 800,00";

    [Theory(DisplayName = "Cada motivo do serviço de PDF vira uma falha do documento")]
    [InlineData(MotivoDaFalhaNaGeracaoDoPdf.NaoConfigurado, FalhaNaGeracaoDoDocumento.ServicoIndisponivel)]
    [InlineData(MotivoDaFalhaNaGeracaoDoPdf.Indisponivel, FalhaNaGeracaoDoDocumento.ServicoIndisponivel)]
    [InlineData(MotivoDaFalhaNaGeracaoDoPdf.TempoEsgotado, FalhaNaGeracaoDoDocumento.TempoEsgotado)]
    [InlineData(MotivoDaFalhaNaGeracaoDoPdf.PedidoRecusado, FalhaNaGeracaoDoDocumento.ArquivoNaoGerado)]
    [InlineData(MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida, FalhaNaGeracaoDoDocumento.ArquivoNaoGerado)]
    [InlineData(MotivoDaFalhaNaGeracaoDoPdf.DocumentoGrandeDemais, FalhaNaGeracaoDoDocumento.ArquivoNaoGerado)]
    [InlineData(MotivoDaFalhaNaGeracaoDoPdf.AcessibilidadeDescumprida, FalhaNaGeracaoDoDocumento.ArquivoNaoGerado)]
    public async Task Gerar_FalhaDoServicoDePdf_Traduz(MotivoDaFalhaNaGeracaoDoPdf motivo, FalhaNaGeracaoDoDocumento esperada)
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConverter = (_, _) => throw new FalhaNaGeracaoDoPdfException(motivo, null);

        await cenario.GerarAsync();

        (cenario.Documento.Situacao, cenario.Documento.Falha).Should().Be((SituacaoDoDocumentoDoResultado.Falhou, esperada));
        cenario.Mensagens.Should().ContainSingle().Which.Should().Contain(motivo.ToString());
    }

    [Fact(DisplayName = "O serviço de PDF cai no segundo PDF: os arquivos anteriores continuam marcados para apagar e nenhum é registrado")]
    public async Task Gerar_FalhaNoSegundoPdf_NadaFicaPronto()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConverter = static (conversao, _) =>
        {
            if (conversao == 2)
                throw new FalhaNaGeracaoDoPdfException(MotivoDaFalhaNaGeracaoDoPdf.Indisponivel, null);
        };

        await cenario.GerarAsync();

        cenario.ChavesGravadas.Should().HaveCount(2);
        ConferirTerminadoSemArquivos(cenario, SituacaoDoDocumentoDoResultado.Falhou, marcados: 3);
    }

    [Fact(DisplayName = "A origem que não consegue ler os dados faz a geração falhar, sem converter nada")]
    public async Task Gerar_LeituraDaOrigemRecusada_ArquivoNaoGerado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.Origem.FalhaNaLeitura = new("teste.versao_ilegivel", "A versão publicada não pôde ser lida.");

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.ArquivoNaoGerado);
        cenario.Passos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Falha ao decifrar ou ao montar os arquivos, ou chave que o armazenamento não aceita, vira arquivo não gerado")]
    public async Task Gerar_FalhaNaDecifragemNaMontagemOuNaChave_ArquivoNaoGerado()
    {
        CenarioDaGeracaoDoDocumento naDecifragem = new();
        naDecifragem.Nomes.DecifrarAsync(Arg.Any<IReadOnlyList<NomeGravado>>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException());
        CenarioDaGeracaoDoDocumento naMontagem = new();
        naMontagem.Origem.FalhaNaMontagem = new InvalidOperationException();
        CenarioDaGeracaoDoDocumento naChave = new() { AoGravarNoArmazenamento = static () => ConferirChave("fora/do/caminho") };

        foreach (CenarioDaGeracaoDoDocumento cenario in new[] { naDecifragem, naMontagem, naChave })
        {
            await cenario.GerarAsync();

            cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.ArquivoNaoGerado);
        }
    }

    [Theory(DisplayName = "O armazenamento que recusa ou não responde vira serviço indisponível, com o registro de onde conferir a permissão")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gerar_ArmazenamentoNaoAceita_ServicoIndisponivel(bool tempoEsgotadoNoCliente)
    {
        Exception recusa = tempoEsgotadoNoCliente ? new TaskCanceledException(DadosDePessoa) : new UnauthorizedAccessException(DadosDePessoa);
        CenarioDaGeracaoDoDocumento cenario = new() { AoGravarNoArmazenamento = () => throw recusa };

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.ServicoIndisponivel);
        cenario.Registrados.Should().BeEmpty();
        cenario.Mensagens.Should().ContainSingle().Which.Should().Contain("selecao/anexos-do-resultado/").And.Contain(recusa.GetType().Name)
            .And.Contain(cenario.Documento.Id.ToString()).And.NotContain("Pessoa Fictícia");
    }

    [Fact(DisplayName = "O prazo que vence durante a gravação no armazenamento continua sendo tempo esgotado")]
    public async Task Gerar_PrazoVenceNaGravacao_TempoEsgotado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoGravarNoArmazenamento = () =>
        {
            cenario.Relogio.Advance(cenario.Documento.PrazoAte - cenario.Relogio.GetUtcNow());
            throw new TaskCanceledException();
        };

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.TempoEsgotado);
    }

    [Fact(DisplayName = "O registro da falha não leva a mensagem da exceção, que pode trazer nome, número ou nota")]
    public async Task Gerar_ExcecaoComDadosDePessoa_NaoVaiAoRegistro()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConverter = static (_, _) => throw new InvalidOperationException(DadosDePessoa, new IOException(DadosDePessoa));

        await cenario.GerarAsync();

        string mensagem = cenario.Mensagens.Should().ContainSingle().Subject;
        mensagem.Should().Contain(cenario.Documento.Id.ToString()).And.Contain(nameof(InvalidOperationException)).And.Contain("ARQUIVO_NAO_GERADO");
        mensagem.Should().NotContain("Pessoa Fictícia").And.NotContain("00000101").And.NotContain("800,00");
    }

    [Theory(DisplayName = "A falha passageira do banco e o conflito de concorrência seguem adiante, e o documento continua em geração")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Gerar_FalhaPassageiraDoBanco_RepeteAMensagem(bool noFim)
    {
        foreach (Exception falha in new Exception[] { NoEntityFramework(passageira: true), new DbUpdateConcurrencyException("Falha fictícia") })
        {
            CenarioDaGeracaoDoDocumento cenario = ComFalhaDoBanco(falha, noFim);

            (await FluentActions.Awaiting(() => cenario.GerarAsync()).Should().ThrowAsync<Exception>()).Which.Should().BeSameAs(falha);

            cenario.Documento.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.EmGeracao);
            cenario.Mensagens.Should().BeEmpty();
        }
    }

    [Theory(DisplayName = "A falha do banco que se repetiria sempre, como uma restrição violada, termina a geração com falha")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Gerar_FalhaDefinitivaDoBanco_ArquivoNaoGerado(bool noFim)
    {
        CenarioDaGeracaoDoDocumento cenario = ComFalhaDoBanco(NoEntityFramework(passageira: false), noFim);

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.ArquivoNaoGerado);
        cenario.Registrados.Should().BeEmpty();
    }

    // A recusa é a do próprio armazenamento para uma chave fora do caminho dos anexos do resultado.
    private static void ConferirChave(string chave) => CaminhoDosAnexosDoResultado.Conferir(chave);

    private static CenarioDaGeracaoDoDocumento ComFalhaDoBanco(Exception falha, bool noFim)
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        if (noFim)
            cenario.AoConferirAsRemocoes = () => throw falha;
        else
            cenario.AoSalvarAMarcacao = () => throw falha;
        return cenario;
    }

    // O Entity Framework entrega a exceção do banco dentro de outra.
    private static InvalidOperationException NoEntityFramework(bool passageira) =>
        new("Falha fictícia", new DbUpdateException("Falha fictícia", new FalhaDoBancoDeTeste(passageira)));
}
