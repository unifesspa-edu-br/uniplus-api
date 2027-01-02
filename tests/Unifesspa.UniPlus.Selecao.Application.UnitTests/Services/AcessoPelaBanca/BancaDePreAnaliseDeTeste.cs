namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>Um formulário obrigatório da fase da chamada: o fim que ele declara e a etapa que produz os dados dele, quando há.</summary>
internal sealed record FormularioPedidoDeTeste(string Codigo, DateTimeOffset? Fim = null, string? EtapaProdutora = null);

/// <summary>A banca que confere os documentos e pede reenvio por ato individual, e a configuração publicada em que ela está.</summary>
internal static class BancaDePreAnaliseDeTeste
{
    /// <summary>A chave da única fase da configuração, que é a da chamada.</summary>
    internal const string FaseDaChamada = "fase_nota";

    /// <summary>A etapa que confere tudo o que a fase da chamada recebe.</summary>
    internal static readonly VinculosDaPreAnalise DaFase = new(FaseDaChamada, null, null);

    internal static BancaDaEtapa Criar(int? limite = null, string? forma = "ESCOLHA_DO_AVALIADOR", RegraDeDeliberacao? deliberacao = null)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave("banca_da_etapa"),
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio),
            deliberacao ?? BancaQueAvaliaCadastrosDeTeste.AtoIndividual());
        return banca.DeclararDistribuicaoDosCadastros(limite, forma, "Pré-análise").IsSuccess
            ? banca : throw new InvalidOperationException("A distribuição de teste é inválida.");
    }

    internal static ConfiguracaoPublicada Configuracao(BancaDaEtapa banca, VinculosDaPreAnalise vinculos, params FormularioPedidoDeTeste[] formularios)
    {
        FaseCronograma fase = FaseSemHomologacao(BancaQueAvaliaCadastrosDeTeste.Fase, BancaDeHomologacao("banca_da_fase"));
        ConfiguracaoPublicada modelo = ConfiguracaoComConsultaAoInepDeTeste.Configuracao([fase], Conferencia(banca, vinculos));
        ColetaDeclarada coleta = new([], [], [.. formularios.Select(formulario => Formulario(formulario, fase.Id))], [], [], [], null);
        return new(modelo.Cronograma, modelo.Avaliacao, modelo.Vagas, modelo.Exigencias, coleta, modelo.DivulgacaoETaxa, null);
    }

    /// <summary>Conclui, na véspera do instante informado, com o pedido de um dado de um formulário da habilitação.</summary>
    internal static ConclusaoDaPreAnalise Concluir(
        AvaliacaoDaConvocacao preAnalise, DesignacaoNaBanca designacao, DateTimeOffset instante)
    {
        ItemCifradoDoPedido item = new(
            Guid.CreateVersion7(), new(null, "NOME_DA_MAE", null), ConteudoCifradoDoParecer.Reidratar([1]), [1]);
        Guid comprovante = Guid.CreateVersion7();
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null,
            [new("HABILITACAO", comprovante, [item])], []);
        return preAnalise.ConcluirPreAnalise(designacao, cifrada, [comprovante], null, instante.AddDays(-1)).Value!;
    }

    /// <summary>A convocação do cadastro passa a pedir os formulários informados, na versão que a chamada segue.</summary>
    internal static void PublicarNaConvocacao(
        (IProcessoSeletivoRepository Processos, IRegistroCodecsEnvelope Codecs, IConvocacaoReader Convocacoes) leituras,
        EncaminhamentoDaConvocacao encaminhamento, BancaDaEtapa banca, params FormularioPedidoDeTeste[] formularios)
    {
        Guid processoId = encaminhamento.ProcessoSeletivoId;
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId);
        DivulgacaoDeTeste.ConfigurarVersao(leituras.Processos, leituras.Codecs, versao, Configuracao(banca, DaFase, formularios));
        leituras.Convocacoes.DaInscricaoAsync(encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns(
            [new ConvocacaoView(encaminhamento.ConvocacaoId, encaminhamento.ChamadaId, encaminhamento.InscricaoId, 1,
                processoId, FaseDaChamada, versao.Id,
                new PeriodoDeEnvioView(CenarioDoParecerDeTeste.Instante.AddDays(-5), CenarioDoParecerDeTeste.Instante.AddDays(5)),
                new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "AC", "Ampla concorrência"))]);
    }

    private static EtapaProcesso Conferencia(BancaDaEtapa banca, VinculosDaPreAnalise vinculos)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Chave("pre_analise"),
            new IdentificacaoDaEtapa("Pré-análise", CaraterEtapa.Conferencia,
                TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "PRE_ANALISE", "Pré-análise", new(false, false, false, false, true)).Value!,
                1, BancaQueAvaliaCadastrosDeTeste.Fase, vinculos),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        etapa.DefinirBancas([banca]);
        return etapa;
    }

    private static FormularioProcesso Formulario(FormularioPedidoDeTeste pedido, Guid faseId)
    {
        FormularioProcesso formulario = ApoioDoFormularioApresentado.Formulario(pedido.Codigo, faseId, comComprovacao: true);
        formulario.DeclararPrazoDeEnvio(new JanelaDeTempo(null, pedido.Fim));
        formulario.DeclararEtapaProdutora(pedido.EtapaProdutora);
        return formulario;
    }
}
