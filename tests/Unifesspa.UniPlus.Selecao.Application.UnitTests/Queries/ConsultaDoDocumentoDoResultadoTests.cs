namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class ConsultaDoDocumentoDoResultadoTests
{
    [Fact(DisplayName = "O documento em geração no prazo aparece em geração, sem falha, data de geração nem arquivos")]
    public async Task Obter_EmGeracao_SemArquivos()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();

        DocumentoDoResultadoDto lido = await LerAsync(cenario);

        (lido.Id, lido.CalculoId, lido.PedidoEm).Should().Be((cenario.Documento.Id, cenario.CalculoId, CenarioDoDocumentoDoResultado.PedidoEm));
        (lido.Situacao.Codigo, lido.Falha, lido.GeradoEm).Should().Be(("EM_GERACAO", null, null));
        lido.Arquivos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A resposta traz a posição e o nome de quem assina, sem a conta de ninguém e sem quem ficou de fora")]
    public async Task Obter_ComAssinantes_SoPosicaoENomeDosAptos()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();

        DocumentoDoResultadoDto lido = await LerAsync(cenario);

        lido.Assinantes.Should().Equal(new AssinanteDoDocumentoDoResultadoDto(1, "Betina Fictícia"), new AssinanteDoDocumentoDoResultadoDto(3, "Breno Fictício"));
        JsonSerializer.Serialize(lido).Should().NotContainAny("conta-ficticia", "INATIVO", "Inativo");
        lido.Assinantes[0].ToString().Should().NotContain("Betina");
    }

    [Fact(DisplayName = "A geração que chegou ao prazo aparece como falha por tempo esgotado, mesmo sem ninguém a ter gravado")]
    public async Task Obter_ForaDoPrazo_FalhouPorTempoEsgotado()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Relogio.SetUtcNow(CenarioDoDocumentoDoResultado.PrazoAte);

        DocumentoDoResultadoDto lido = await LerAsync(cenario);

        (lido.Situacao.Codigo, lido.Falha!.Codigo).Should().Be(("FALHOU", "TEMPO_ESGOTADO"));
        lido.Arquivos.Should().BeEmpty();
    }

    [Theory(DisplayName = "A falha gravada aparece com o motivo, e o descarte não tem motivo")]
    [InlineData(false, "FALHOU", "SERVICO_INDISPONIVEL")]
    [InlineData(true, "DESCARTADO", null)]
    public async Task Obter_TerminadoSemArquivos_DizComoTerminou(bool descartado, string situacao, string? falha)
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        _ = descartado ? cenario.Documento.Descartar() : cenario.Documento.Falhar(FalhaNaGeracaoDoDocumento.ServicoIndisponivel);

        DocumentoDoResultadoDto lido = await LerAsync(cenario);

        (lido.Situacao.Codigo, lido.Falha?.Codigo).Should().Be((situacao, falha));
        lido.Arquivos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento pronto traz os arquivos na ordem de publicação, com o nome e o tamanho de cada um, mesmo depois do prazo")]
    public async Task Obter_Pronto_ArquivosNaOrdemDePublicacao()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        cenario.Relogio.SetUtcNow(CenarioDoDocumentoDoResultado.PrazoAte.AddDays(1));

        DocumentoDoResultadoDto lido = await LerAsync(cenario);

        (lido.Situacao.Codigo, lido.Falha, lido.GeradoEm).Should().Be(("PRONTO", null, CenarioDoDocumentoDoResultado.PedidoEm.AddMinutes(2)));
        lido.Arquivos.Select(static arquivo => (arquivo.Anexo.Codigo, arquivo.Parte, arquivo.TotalDePartes, arquivo.Nome, arquivo.TamanhoEmBytes))
            .Should().Equal(("CLASSIFICACAO", 1, 2, "anexo-i-parte-1.pdf", 100), ("CLASSIFICACAO", 2, 2, "anexo-i-parte-2.pdf", 200),
                ("CLASSIFICACAO", 1, 1, "anexo-i.ods", 250), ("LISTA_DE_ESPERA", 1, 1, "anexo-ii.pdf", 300),
                ("LISTA_DE_ESPERA", 1, 1, "anexo-ii.ods", 350));
        lido.Arquivos.Select(static arquivo => arquivo.Formato.Codigo).Should().Equal("PDF", "PDF", "ODS", "PDF", "ODS");
        lido.Arquivos.Select(static arquivo => arquivo.Id).Should().Equal(cenario.Documento.Arquivos.Select(static arquivo => arquivo.Id));
    }

    [Fact(DisplayName = "O documento substituído aparece como substituído e sem arquivos")]
    public async Task Obter_Substituido_SemArquivos()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        cenario.Documento.EncerrarPorNovaEmissao(CenarioDoDocumentoDoResultado.PrazoAte);

        DocumentoDoResultadoDto lido = await LerAsync(cenario);

        (lido.Situacao.Codigo, lido.Falha).Should().Be(("SUBSTITUIDO", null));
        lido.Arquivos.Should().BeEmpty();
    }

    [Theory(DisplayName = "A resposta diz se a conta abre os arquivos: exige as duas permissões na unidade da fase, e nada é registrado")]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    public async Task Obter_DizSeAContaAbreOsArquivos_SemRegistrar(bool comIdentificadores, bool comSensiveis, bool esperado)
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        if (!comIdentificadores) conta.NaUnidade(PermissaoSelecao.DadosIdentificadoresConsultar, Guid.CreateVersion7());
        if (!comSensiveis) conta.NaUnidade(PermissaoSelecao.DadosSensiveisConsultar, Guid.CreateVersion7());

        DocumentoDoResultadoDto lido = await LerAsync(cenario, conta);

        lido.ContaPodeAbrirArquivos.Should().Be(esperado);
        await conta.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "O documento que não existe, o de outro item e o pedido por versão de outro processo recebem a mesma recusa")]
    public async Task Obter_ForaDoItem_MesmaRecusa()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        Guid documento = cenario.Documento.Id;
        ObterDocumentoDoResultadoQuery[] foraDoItem =
        [
            new(cenario.ProcessoId, cenario.Item, Guid.CreateVersion7()),
            new(cenario.ProcessoId, cenario.OutroItem, documento),
            new(Guid.CreateVersion7(), cenario.Item, documento),
        ];

        foreach (ObterDocumentoDoResultadoQuery query in foraDoItem)
        {
            Result<DocumentoDoResultadoDto> resposta = await cenario.Consulta().ObterAsync(query, CancellationToken.None);
            resposta.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        }
    }

    private static async Task<DocumentoDoResultadoDto> LerAsync(
        CenarioDoDocumentoDoResultado cenario, DecisoesDeAcessoDeTeste? conta = null)
    {
        Result<DocumentoDoResultadoDto> lido = await ObterDocumentoDoResultadoQueryHandler.Handle(
            new(cenario.ProcessoId, cenario.Item, cenario.Documento.Id), cenario.Consulta(conta), CancellationToken.None);
        return lido.Value!;
    }
}
