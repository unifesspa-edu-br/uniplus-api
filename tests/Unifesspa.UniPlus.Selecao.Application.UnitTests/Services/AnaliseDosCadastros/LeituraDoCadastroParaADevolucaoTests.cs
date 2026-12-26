namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que a devolução lê antes dos bloqueios, sob a permissão de conduzir a banca.</summary>
public sealed class LeituraDoCadastroParaADevolucaoTests
{
    private static readonly PermissaoSelecao[] DeQuemConduz =
        [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar, PermissaoSelecao.AvaliacoesConduzir];

    [Fact]
    public async Task Ler_DocumentoQueQuemConduzNaoPodeAbrir_DaOMesmoETagDaConsultaDoCadastro()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        // O público da etapa depende da renda, que ninguém declarou: o documento entregue não se abre.
        cenario.Etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"));
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        cenario.EntregarNaInscricao(cenario.Exigencias[0].DocumentoExigido!);
        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        CadastroLidoParaADevolucao lido = (await cenario.LerParaADevolucaoAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.Itens.Should().ContainSingle().Which.Situacao.Codigo.Should().Be("ENTREGUE_SEM_ACESSO");
        RevisaoDoCadastro.ETagDe(CenarioDaConsultaDosCadastros.VersaoDaLinha, lido.Documentos.ComprovantesDaRevisao,
            lido.Documentos.EscolhaDaListaId).Should().Be(aberto.ETag);
    }

    [Fact]
    public async Task Ler_QuemSoAvalia_RecusaSemLerOCadastro()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);

        Result<CadastroLidoParaADevolucao> resultado = await cenario.LerParaADevolucaoAsync(cadastro.Avaliacao.Id);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AtoDaBancaErrorCodes.DesignacaoMudou);
        await cenario.Reader.DidNotReceiveWithAnyArgs().ObterAsync(default!, default, default);
        PermissionRequirement conduzir = PermissaoSelecao.AvaliacoesConduzir.Requisito;
        await cenario.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Cast<DecisaoNegada>().Single().Requisito == conduzir),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ler_ChamadaComVotacaoEVigenteIndividual_LeOCadastroPelaVersaoDaChamada()
    {
        CenarioDaConsultaDosCadastros cenario = new(
            BancaQueAvaliaCadastrosDeTeste.Criar(tipo: TipoDeBanca.AnaliseDocumental, modo: ModoDeDeliberacao.ColegiadaComVotacao), DeQuemConduz);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());
        PublicarNoMesmoLugar(cenario, BancaQueAvaliaCadastrosDeTeste.Criar(tipo: TipoDeBanca.AnaliseDocumental));

        (await cenario.LerParaADevolucaoAsync(cadastro.Avaliacao.Id)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Ler_ChamadaEmQueABancaNaoAnalisaCadastros_RespondeNaoEncontradoSemLerOsDocumentos()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        BancaDaEtapa analisa = cenario.Banca;
        CadastroRecebido cadastro = cenario.Receber(PublicarNoMesmoLugar(cenario, BancaQueAvaliaCadastrosDeTeste.QueConfereEPedeReenvio()));
        PublicarNoMesmoLugar(cenario, analisa);

        Result<CadastroLidoParaADevolucao> resultado = await cenario.LerParaADevolucaoAsync(cadastro.Avaliacao.Id);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
        await cenario.Envios.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
        await cenario.Envios.DidNotReceiveWithAnyArgs().ListarDocumentosAsync(default!, default!, default);
    }

    /// <summary>Publica outra versão com a banca informada no lugar da banca do cenário.</summary>
    private static Guid PublicarNoMesmoLugar(CenarioDaConsultaDosCadastros cenario, BancaDaEtapa banca) =>
        cenario.Processo.Publicar([BancasDaChamadaDeTeste.Etapa(1, null, BancaDaEtapa.ReconstruirDosDadosSalvos(
            cenario.Banca.Chave, cenario.Banca.Id, banca.Tipo, banca.RegraDeDeliberacao))]);

    [Fact]
    public async Task Ler_CadastroQueNaoEDaBanca_RecusaComoNaoEncontrado()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        cenario.Publicar();

        Result<CadastroLidoParaADevolucao> resultado = await cenario.LerParaADevolucaoAsync(Guid.CreateVersion7());

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
    }
}
