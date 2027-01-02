namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using AvaliacaoDaConvocacao = Unifesspa.UniPlus.Selecao.Domain.Entities.AvaliacaoDaConvocacao;

/// <summary>
/// Uma chamada publicada com uma banca de pré-análise e outra que decide, os cadastros que as pessoas receberam e quem conduz a banca.
/// </summary>
internal sealed class CenarioDoAvisoDaPreAnalise
{
    internal const string Documentos = "DOCUMENTOS";
    internal const string Renda = "RENDA";
    internal const string NomeDoProcesso = "Processo Seletivo de Teste 2027";
    internal static readonly DateTimeOffset Fim = new(2027, 2, 10, 23, 59, 59, TimeSpan.Zero);
    internal static readonly DateTimeOffset Publicacao = Fim.AddDays(-30);

    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly List<CadastroNaBanca> _cadastros = [];
    private readonly List<ConvocacaoView> _convocacoes = [];
    private readonly List<SituacaoDoPreenchimentoDaConvocacao> _situacoes = [];

    internal CenarioDoAvisoDaPreAnalise()
    {
        Banca = new(ProcessoId, PreAnalise.Id, Guid.CreateVersion7());
        Publicar(permite: false, new FormularioPedidoDeTeste(Documentos));
        ResponderPelasLeituras();
    }

    internal Guid ProcessoId { get; } = Guid.CreateVersion7();
    internal BancaDaEtapa PreAnalise { get; } = BancaDePreAnaliseDeTeste.Criar();
    internal BancaDaEtapa Analise { get; } = BancaQueAvaliaCadastrosDeTeste.Criar();
    internal BancaNaChamada Banca { get; }
    internal List<DesignacaoNaBanca> Conducao { get; } = [];
    internal List<DesignacaoNaBanca> EmExercicio { get; } = [];
    internal HashSet<string> ContasSemEndereco { get; } = [];
    internal HashSet<string> ContasComFalhaNoEndereco { get; } = [];
    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal IPreenchimentoDaConvocacaoRepository Preenchimentos { get; } = Substitute.For<IPreenchimentoDaConvocacaoRepository>();
    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    internal IContatoDaPessoaNoProcessoRepository Contatos { get; } = Substitute.For<IContatoDaPessoaNoProcessoRepository>();
    internal IInscricaoRepository Inscricoes { get; } = Substitute.For<IInscricaoRepository>();
    internal ICadastroDaBancaRepository CadastrosDasBancas { get; } = Substitute.For<ICadastroDaBancaRepository>();
    internal HashSet<Guid> InscricoesCanceladas { get; } = [];
    internal HashSet<Guid> BancasEncerradas { get; } = [];
    internal LoggerCapturadoDeTeste<QuemAvisarDaPreAnalise> LogDeQuemAvisar { get; } = new();

    internal ChamadasDoProcesso LeituraDasChamadas => new(Chamadas, Processos, Codecs);

    internal PreAnalisesSemConclusao PreAnalises => new(new CadastrosPendentesDaPreAnalise(Avaliacoes, CadastrosDasBancas, Inscricoes),
        new FormulariosDaBancaNaConvocacao(Convocacoes, Processos, Codecs), Preenchimentos);

    internal QuemAvisarDaPreAnalise QuemAvisar => new(Designacoes, Contatos, LogDeQuemAvisar);

    internal static string EnderecoDe(string conta) => $"{conta}@unifesspa.edu.br";

    internal LoggerCapturadoDeTeste<AvisoDePreAnaliseSemConclusao> LogDoAviso { get; } = new();

    internal AvisoDePreAnaliseSemConclusaoOptions Opcoes { get; } = new();

    /// <summary>O aviso lido no instante dado, cada banca num escopo próprio como na aplicação.</summary>
    internal AvisoDePreAnaliseSemConclusao Aviso(DateTimeOffset agora)
    {
        ServiceCollection servicos = new();
        servicos.AddSingleton(Processos).AddSingleton(Avaliacoes);
        servicos.AddScoped(_ => new AvisosDaPreAnaliseDaBanca(LeituraDasChamadas, PreAnalises, QuemAvisar, Processos));
        return new(servicos.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), new FakeTimeProvider(agora),
            Options.Create(Opcoes), LogDoAviso);
    }

    /// <summary>A versão que a chamada fixou, com os formulários da fase, na pré-análise e na banca que decide.</summary>
    internal void Publicar(bool? permite, params FormularioPedidoDeTeste[] formularios)
    {
        _versoes.Clear();
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            ProcessoId, Documento(1), Guid.CreateVersion7(), "conta-de-teste", Publicacao.AddDays(-1));
        Guardar(versao, permite, formularios);
    }

    /// <summary>Uma retificação que declara outros fins para os formulários.</summary>
    internal void Retificar(params FormularioPedidoDeTeste[] formularios) => Guardar(
        VersaoConfiguracao.Suceder(_versoes[^1], Documento(2), Guid.CreateVersion7(), "conta-de-teste", Publicacao.AddDays(1)),
        permite: false, formularios);

    internal DesignacaoNaBanca Designacao(string conta, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante) => DesignacaoNaBanca.Criar(
        PreAnalise.Id, new PessoaDaBanca("emissor-de-teste", conta), TitularidadeNaBanca.Titular, funcao, Publicacao);

    /// <summary>A pessoa integrante em exercício, que pode receber cadastros.</summary>
    internal DesignacaoNaBanca Avaliadora(string conta)
    {
        DesignacaoNaBanca designacao = Designacao(conta);
        EmExercicio.Add(designacao);
        return designacao;
    }

    /// <summary>Quem preside ou é vice, em exercício.</summary>
    internal DesignacaoNaBanca Dirigente(string conta, FuncaoNaBanca funcao = FuncaoNaBanca.Presidencia)
    {
        DesignacaoNaBanca designacao = Designacao(conta, funcao);
        Conducao.Add(designacao);
        EmExercicio.Add(designacao);
        return designacao;
    }

    /// <summary>Um cadastro que a pessoa recebeu na pré-análise, com os formulários que a convocação enviou.</summary>
    internal CadastroNaBanca NovoCadastro(DesignacaoNaBanca com, params string[] enviados)
    {
        VersaoConfiguracao versao = _versoes[0];
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(Banca.ChamadaId, NumeroDaChamada.Criar(1).Value!, ProcessoId, versao.Id),
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), PreAnalise.Id, PreAnalise.Id, Publicacao);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        avaliacao.Assumir(com, Publicacao);
        CadastroNaBanca cadastro = new(
            avaliacao, versao.Id, Banca.ChamadaId, encaminhamento.ConvocacaoId, encaminhamento.InscricaoId);
        _cadastros.Add(cadastro);
        Convocar(cadastro);
        Enviar(cadastro, enviados.Length == 0 ? [Documentos] : enviados);
        return cadastro;
    }

    /// <summary>O envio dos formulários nesta convocação; sem nenhum, ela nada enviou.</summary>
    internal void Enviar(CadastroNaBanca cadastro, params string[] formularios)
    {
        _situacoes.RemoveAll(situacao => situacao.ConvocacaoId == cadastro.ConvocacaoId);
        _situacoes.AddRange(formularios.Select(formulario => new SituacaoDoPreenchimentoDaConvocacao(
            cadastro.ConvocacaoId, formulario, SituacaoDoPreenchimento.Enviado, Publicacao)));
    }

    /// <summary>O cadastro passa a outra pessoa da banca.</summary>
    internal static void Passar(CadastroNaBanca cadastro, DesignacaoNaBanca para) => cadastro.Avaliacao.Atribuir(
        para, new PessoaDaBanca("emissor-de-teste", "presidencia"), TextoSensivelCifrado.Reidratar([1]), Publicacao);

    internal void ExcluirAConvocacao(CadastroNaBanca cadastro) =>
        _convocacoes.RemoveAll(convocacao => convocacao.Id == cadastro.ConvocacaoId);

    private void Convocar(CadastroNaBanca cadastro) => _convocacoes.Add(new(
        cadastro.ConvocacaoId, Banca.ChamadaId, cadastro.InscricaoId, 1, ProcessoId, BancaDePreAnaliseDeTeste.FaseDaChamada,
        cadastro.VersaoConfiguracaoId, new PeriodoDeEnvioView(Publicacao, Fim),
        new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "AC", "Ampla concorrência")));

    private static Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado Documento(byte conteudo) =>
        new([conteudo], "0.0.22", "canonical-json/sha256@v1", new string('a', 64));

    private void Guardar(VersaoConfiguracao versao, bool? permite, FormularioPedidoDeTeste[] formularios)
    {
        _versoes.Add(versao);
        EnvelopeReidratado lida = new(
            Configuracao(permite, formularios),
            DadosEdital.Criar("001/2027", Publicacao, Fim, Guid.CreateVersion7()).Value!, new string('a', 64), "America/Belem",
            retificacao: null, conformidade: null, dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada());
        Codecs.LeAVersao("0.0.22").Returns(true);
        Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(lida));
    }

    private ConfiguracaoPublicada Configuracao(bool? permite, FormularioPedidoDeTeste[] formularios)
    {
        ConfiguracaoPublicada modelo =
            BancaDePreAnaliseDeTeste.Configuracao(PreAnalise, BancaDePreAnaliseDeTeste.DaFase, formularios);
        foreach (FormularioProcesso formulario in modelo.Coleta.Formularios)
        {
            formulario.DeclararEnvioComOCadastroEmAnalise(permite);
        }

        EtapaProcesso analise = ConfiguracaoComConsultaAoInepDeTeste.Etapa(
            "analise", "ENTREVISTA", notaDeOrigemNoEnem: false, BancaQueAvaliaCadastrosDeTeste.Fase, [Analise]);
        return new(modelo.Cronograma,
            new AvaliacaoDeclarada([.. modelo.Avaliacao.Etapas, analise], modelo.Avaliacao.CriteriosDesempate, modelo.Avaliacao.Classificacao),
            modelo.Vagas, modelo.Exigencias, modelo.Coleta, modelo.DivulgacaoETaxa, null);
    }

    private void ResponderPelasLeituras()
    {
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _versoes.ToList());
        Processos.ListarBancasNoCadastroDaUnidadeAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([]);
        Processos.ObterNomeAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(NomeDoProcesso);
        Chamadas.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => [new ChamadaPublicadaView(
            Banca.ChamadaId, 1, BancaDePreAnaliseDeTeste.FaseDaChamada, _versoes[0].Id, Publicacao, Publicacao, Fim, Excluida: false)]);
        Convocacoes.DasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => _convocacoes.Where(c => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(c.InscricaoId)).ToList());
        Preenchimentos.ListarSituacoesDasConvocacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => _situacoes.Where(s => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(s.ConvocacaoId)).ToList());
        Avaliacoes.ListarBancasEChamadasComCadastroEmAnaliseAsync(Arg.Any<CancellationToken>()).Returns([Banca]);
        Avaliacoes.ListarEmAnaliseNaChamadaAsync(Arg.Any<BancaNaChamada>(), Arg.Any<CancellationToken>())
            .Returns(pedido => pedido.Arg<BancaNaChamada>() == Banca ? _cadastros.ToList() : []);
        ResponderPelasInscricoesEBancas();
        ResponderPelasPessoas();
    }

    // O resumo só é respondido a quem o pede sem nome nem CPF.
    private void ResponderPelasInscricoesEBancas()
    {
        Inscricoes.ObterResumosAsync(ProcessoId, Arg.Any<IReadOnlyList<Guid>>(),
                new DadosPessoaisLidosNaListagem(false, false), Arg.Any<CancellationToken>())
            .Returns(pedido => pedido.Arg<IReadOnlyList<Guid>>().Select(Resumo).ToList());
        CadastrosDasBancas.ListarEncerradasAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => pedido.Arg<IReadOnlyCollection<Guid>>().Where(BancasEncerradas.Contains).ToHashSet());
    }

    private ResumoDaInscricaoDoProcesso Resumo(Guid inscricaoId) => new(inscricaoId, "1",
        InscricoesCanceladas.Contains(inscricaoId) ? SituacaoInscricao.Cancelada : SituacaoInscricao.Enviada,
        Guid.CreateVersion7(), null, null, null, null, Publicacao);

    private void ResponderPelasPessoas()
    {
        Designacoes.ListarNaConducaoDoTrabalhoAsync(PreAnalise.Id, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_ => Conducao.ToList());
        Designacoes.ListarEmExercicioAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_ => EmExercicio.ToList());
        Contatos.ListarEmailsInstitucionaisAsync(ProcessoId, Arg.Any<IReadOnlyCollection<PessoaDaBanca>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => Enderecos(pedido.Arg<IReadOnlyCollection<PessoaDaBanca>>()));
    }

    private IReadOnlyList<Email> Enderecos(IReadOnlyCollection<PessoaDaBanca> pessoas)
    {
        string[] contas = [.. pessoas.Select(static pessoa => pessoa.ContaId)];
        return contas.Any(ContasComFalhaNoEndereco.Contains)
            ? throw new InvalidOperationException("O endereço não pôde ser decifrado.")
            : [.. contas.Where(conta => !ContasSemEndereco.Contains(conta)).Select(static conta => Email.Criar(EnderecoDe(conta)).Value!)];
    }
}
