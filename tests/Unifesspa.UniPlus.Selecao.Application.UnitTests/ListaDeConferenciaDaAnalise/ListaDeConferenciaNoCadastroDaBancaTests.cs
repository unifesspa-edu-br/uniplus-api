namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ListaDeConferenciaDaAnalise;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que a banca confere e relê quando a unidade escolhe a lista de conferência da análise.</summary>
public sealed class ListaDeConferenciaNoCadastroDaBancaTests
{
    private const string Legivel = "O documento está legível.";
    private const string Assinado = "O documento está assinado.";
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact(DisplayName = "Com lista escolhida, a banca confere todos os itens dela no lugar dos do edital")]
    public async Task Abrir_ListaEscolhida_SubstituiOsItensDoEdital()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(CenarioDaConsultaDosCadastros.Item("escola", 1,
            ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Escola, Operador.Igual, "PUBLICA"))), cenario.Designacao);
        Escolher(cenario, Legivel, Assinado);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Select(static item => (item.Chave, item.Texto, item.Resposta))
            .Should().Equal(("item_1", Legivel, null), ("item_2", Assinado, null));
    }

    [Fact(DisplayName = "A troca da lista muda a versão do cadastro, e a devolução confere a mesma versão da consulta")]
    public async Task Abrir_ListaTrocada_MudaAVersaoQueADevolucaoConfere()
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        Escolher(cenario, Legivel);
        string antes = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ETag;
        EscolhaDaListaDeConferencia troca = Escolher(cenario, Assinado);

        string depois = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ETag;
        DocumentosRelidos relidos = (await cenario.LerParaADevolucaoAsync(cadastro.Avaliacao.Id)).Value!.Documentos;
        relidos.EscolhaDaListaId.Should().Be(troca.Id);
        RevisaoDoCadastro.ETagDe(cadastro.VersaoDaAvaliacao, relidos.ComprovantesDaRevisao, relidos.EscolhaDaListaId).Should().Be(depois);
        depois.Should().NotBe(antes);
    }

    [Theory(DisplayName = "Depois da troca, o que foi marcado mostra o texto lido e a resposta só fica no item que não mudou")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_MarcacoesDeListaTrocada_ConservamTextoLidoERespostaDoItemIgual(bool devolvido)
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        MarcarNoParecer(cenario, cadastro, Escolher(cenario, Legivel, Assinado), devolvido);
        Escolher(cenario, "O documento está inteiro.", Assinado);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Select(static item => item.Resposta).Should().Equal(null, "ATENDIDO");
        string[] noParecer = [.. aberto.ParecerVigente?.Marcacoes.Select(static marcacao => marcacao.Texto) ?? []];
        noParecer.Should().Equal(devolvido ? [] : [Legivel, Assinado]);
    }

    [Fact(DisplayName = "O parecer marcado antes de a unidade escolher a lista mostra o texto do edital")]
    public async Task Abrir_ParecerAnteriorAEscolha_MostraOTextoDoEdital()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        ParecerVigenteNoCadastroAbertoTests.Registrar(cenario, cadastro.Avaliacao);
        Escolher(cenario, Legivel);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ParecerVigente!.Marcacoes.Should().ContainSingle()
            .Which.Texto.Should().Be($"Conferir {ParecerVigenteNoCadastroAbertoTests.ItemVisivel}");
        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().BeNull();
    }

    [Fact(DisplayName = "A banca que a unidade cadastrou confere a lista escolhida para a análise")]
    public async Task Conferir_BancaCadastradaPelaUnidade_UsaAListaDaAnalise()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        EscolhaDaListaDeConferencia escolha = Escolher(cenario, Legivel);
        Guid cadastrada = Guid.CreateVersion7();
        cenario.Processo.BancasDaUnidade.Add(new(cadastrada, cenario.Banca.Id, "Banca cadastrada"));
        ConfiguracaoVigente versao = (await cenario.Processo.Configuracoes.LerDaVersaoAsync(
            cenario.Processo.ProcessoId, cadastro.Encaminhamento.VersaoConfiguracaoId, CancellationToken.None)).Value!;
        BancaDaEtapa banca = versao.Configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas)
            .Single(banca => banca.Id == cadastrada);

        EscolhaDaListaDeConferencia? emVigor = await cenario.ItensDeConferencia()
            .EscolhaEmVigorAsync(new(versao, banca, cadastro.Encaminhamento), CancellationToken.None);

        emVigor.Should().BeSameAs(escolha);
    }

    [Fact(DisplayName = "Com lista escolhida, o voto precisa responder os itens dela e guarda o texto lido")]
    public async Task Votar_ListaEscolhida_ExigeOsItensEGuardaOTextoLido()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        Escolher(caso.Cenario, Legivel);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsFailure.Should().BeTrue();
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro, marcacoes: [new("item_1", "ATENDIDO")])).IsSuccess.Should().BeTrue();
        Escolher(caso.Cenario, Assinado);

        VotacaoDaAvaliacaoDto votacao = (await caso.Cenario.Atos.ConsultarVotacaoAsync(caso.Cadastro)).Value!;

        votacao.MinhaParticipacao.MeuVoto!.Marcacoes.Should().ContainSingle().Which.Texto.Should().Be(Legivel);
    }

    private static void MarcarNoParecer(
        CenarioDaConsultaDosCadastros cenario, CadastroRecebido cadastro, EscolhaDaListaDeConferencia lida, bool devolvido)
    {
        ParecerDaBanca parecer = ParecerVigenteNoCadastroAbertoTests.Registrar(cenario, cadastro.Avaliacao);
        ConteudoDasMarcacoes marcacoes = new(parecer.Id, lida.Id,
            [.. lida.Itens.Select(static item => new MarcacaoConferida(item.Chave.Valor, RespostaDaConferencia.Atendido))]);
        cenario.Cifrador.DecifrarMarcacoesAsync(parecer.Id, parecer.Marcacoes, Arg.Any<CancellationToken>()).Returns(marcacoes);
        cenario.Cifrador.DecifrarAsync(parecer, Arg.Any<CancellationToken>()).Returns(
            new ParecerEmClaro(new(parecer.Id, true, null, "Aceito."), [], marcacoes));
        if (devolvido)
        {
            UltimaDevolucaoNoCadastroAbertoTests.Devolver(cenario, cadastro.Avaliacao);
        }
    }

    private static EscolhaDaListaDeConferencia Escolher(CenarioDaConsultaDosCadastros cenario, params string[] textos)
    {
        ListaDeConferenciaCopiada lista = new(Guid.CreateVersion7(), "documentos", "Documentos",
            [.. textos.Select(static (texto, indice) => new ItemDaListaCopiado(BancasDaChamadaDeTeste.Chave($"item_{indice + 1}"), texto))]);
        EscolhaDaListaDeConferencia escolha = EscolhaDaListaDeConferencia.Registrar(cenario.Processo.ProcessoId, cenario.Banca.Id,
            cenario.Escolhas.Escolhas.LastOrDefault(), lista, CenarioDaConsultaDosCadastros.Pessoa, CenarioDaConsultaDosCadastros.Instante);
        cenario.Escolhas.Adicionar(escolha);
        return escolha;
    }
}
