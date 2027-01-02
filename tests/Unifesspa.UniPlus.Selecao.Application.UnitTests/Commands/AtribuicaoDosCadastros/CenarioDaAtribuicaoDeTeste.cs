namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A banca sem cadastros, a presidência que atribui e a pessoa designada que recebe. A versão que as chamadas seguem é anterior à vigente.
/// Cada teste cria os cadastros e altera só a condição que quer conferir. A banca informada pode ser a de pré-análise, que confere o
/// formulário <see cref="Formulario"/>.
/// </summary>
internal sealed class CenarioDaAtribuicaoDeTeste
{
    internal const string Justificativa = "Redistribuição por afastamento.";
    private const string Formulario = "DOCUMENTOS";
    internal static readonly PessoaDaBanca Presidencia = new("emissor-de-teste", "presidencia");
    internal static readonly DateTimeOffset Instante = DivulgacaoDeTeste.DentroDoPeriodo;
    internal static readonly TextoSensivelCifrado Cifrada = TextoSensivelCifrado.Reidratar([7, 7, 7]);
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly List<CadastroNaBanca> _cadastros = [];
    private readonly List<ConvocacaoView> _convocacoes = [];
    private readonly List<SituacaoDoPreenchimentoDaConvocacao> _situacoes = [];
    private readonly List<ChamadaPublicadaView> _chamadas = [];
    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly BancaDaEtapa _banca;

    internal CenarioDaAtribuicaoDeTeste(BancaDaEtapa? naVersaoDaChamada = null)
    {
        _banca = naVersaoDaChamada ?? BancaQueAvaliaCadastrosDeTeste.Criar();
        VersaoDaChamada = VersaoCom(_banca);
        VersaoConfiguracao vigente = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        Ato = new(vigente.Id, new UnidadeDaFase(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId), Guid.CreateVersion7(),
            VinculosDaBanca.From(Guid.CreateVersion7(), _banca.Id, Guid.CreateVersion7(), vigente.Id).Value!);
        Destino = Designacao("avaliadora");
        DesignacaoId = Destino.Id;
        _usuario.Issuer.Returns(Presidencia.Emissor);
        _usuario.UserId.Returns(Presidencia.ContaId);
        Relogio.GetUtcNow().Returns(Instante);
        DefinirVigente(vigente);
        PrepararLeituras();
    }

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal IInscricaoDoSujeitoNoProcesso Inscricoes { get; } = Substitute.For<IInscricaoDoSujeitoNoProcesso>();
    internal ICifradorDeTextoSensivel Cifrador { get; } = Substitute.For<ICifradorDeTextoSensivel>();
    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();
    internal IPreenchimentoDaConvocacaoRepository Preenchimentos { get; } = Substitute.For<IPreenchimentoDaConvocacaoRepository>();
    internal TimeProvider Relogio { get; } = Substitute.For<TimeProvider>();
    internal Guid ProcessoId { get; } = Guid.CreateVersion7();
    internal VersaoConfiguracao VersaoDaChamada { get; }
    internal AtoAutorizadoDaBanca Ato { get; }
    internal DesignacaoNaBanca Destino { get; }
    internal Guid? DesignacaoId { get; set; }
    internal string? TextoDaJustificativa { get; set; } = Justificativa;

    internal Task<Result<CadastrosAtribuidosDto>> AtribuirAsync(params Guid[]? avaliacaoIds)
    {
        InicioDaAnaliseDaConvocacao inicio = new(Chamadas, Processos, _codecs, DivulgacaoDeTeste.Fuso());
        ConferenciaDaAtribuicao conferencia = new(Processos, new(Designacoes, Inscricoes),
            new(new ConfiguracaoVigenteDoProcesso(Processos, _codecs), Avaliacoes, inicio,
                new(new(Convocacoes, Processos, _codecs), Preenchimentos, inicio)));
        return AtribuirCadastrosCommandHandler.Handle(new(ProcessoId, Ato, avaliacaoIds, DesignacaoId, TextoDaJustificativa),
            new(Cifrador, Avaliacoes), new(Processos, Composicoes, Designacoes, Avaliacoes), new(Verificador, conferencia, Avaliacoes, Unidade),
            new AutoriaDoAto(_usuario, Relogio), CancellationToken.None);
    }

    /// <summary>Um cadastro da banca, livre ou com a designação informada, de uma chamada que segue a versão informada.</summary>
    /// <param name="fimDoEnvio">O fim do período de envio da chamada; sem informar, a véspera.</param>
    internal AvaliacaoDaConvocacao NovoCadastro(
        DesignacaoNaBanca? com = null, VersaoConfiguracao? versao = null, DateTimeOffset? fimDoEnvio = null)
    {
        Guid versaoId = (versao ?? VersaoDaChamada).Id;
        DateTimeOffset fim = fimDoEnvio ?? Instante.AddDays(-1);
        ChamadaPublicadaView chamada = new(
            Guid.CreateVersion7(), 1, BancaQueAvaliaCadastrosDeTeste.ChaveDaFase, versaoId, fim.AddDays(-5), fim.AddDays(-5), fim, Excluida: false);
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(chamada.ChamadaId, NumeroDaChamada.Criar(1).Value!, ProcessoId, versaoId), new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), _banca.Id, _banca.Id, Instante);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        if (com is not null) avaliacao.Assumir(com, Instante);
        _chamadas.Add(chamada);
        _cadastros.Add(new(avaliacao, versaoId, chamada.ChamadaId, encaminhamento.ConvocacaoId, encaminhamento.InscricaoId));
        _convocacoes.Add(new(encaminhamento.ConvocacaoId, chamada.ChamadaId, encaminhamento.InscricaoId, 1, ProcessoId,
            BancaDePreAnaliseDeTeste.FaseDaChamada, versaoId, new(fim.AddDays(-5), fim), new(Guid.CreateVersion7(), "AC", "Ampla concorrência")));
        return avaliacao;
    }

    /// <summary>A pessoa convocada envia o formulário que a banca de pré-análise confere.</summary>
    internal void Enviar(AvaliacaoDaConvocacao avaliacao) => _situacoes.Add(new(
        _cadastros.Single(cadastro => cadastro.Avaliacao.Id == avaliacao.Id).ConvocacaoId, Formulario, SituacaoDoPreenchimento.Enviado, Instante));

    internal DesignacaoNaBanca Designacao(string conta) => DesignacaoNaBanca.Criar(
        _banca.Id, new PessoaDaBanca("emissor-de-teste", conta), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    /// <summary>Outra versão da configuração, em que a mesma banca declara outro limite.</summary>
    internal VersaoConfiguracao OutraVersaoComLimite(int? limite)
    {
        BancaDaEtapa banca = BancaDaEtapa.ReconstruirDosDadosSalvos(_banca.Chave, _banca.Id, _banca.Tipo, _banca.RegraDeDeliberacao);
        return banca.DeclararDistribuicaoDosCadastros(limite, forma: null, "Entrevista 1").IsSuccess
            ? VersaoCom(banca) : throw new InvalidOperationException("A distribuição de teste é inválida.");
    }

    /// <summary>Enquanto o pedido espera pelos bloqueios, o cadastro passa à designação.</summary>
    internal void MudarDuranteAEspera(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca quemRecebeu) =>
        Avaliacoes.When(repositorio => repositorio.TravarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), _banca.Id, Arg.Any<CancellationToken>()))
            .Do(_ => avaliacao.Atribuir(quemRecebeu, Presidencia, Cifrada, Instante));

    internal void DecidirAcesso(ResultadoDoAcesso resultado) =>
        Verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));

    internal void EntrarEmVigorOutraVersao() => DefinirVigente(DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId));

    internal void DefinirVigente(VersaoConfiguracao? versao) =>
        Processos.ObterVersaoVigenteAsync(ProcessoId, Instante, Arg.Any<CancellationToken>()).Returns(versao);

    internal void RetirarODestinoDoExercicio(DesignacaoNaBanca? emExercicio = null) =>
        Designacoes.ObterEmExercicioAsync(_banca.Id, Destino.Pessoa, Instante, Arg.Any<CancellationToken>()).Returns(emExercicio);

    internal void InscreverODestino() =>
        Inscricoes.TemInscricaoEnviadaAsync(Destino.Pessoa.Emissor, Destino.Pessoa.ContaId, ProcessoId, Arg.Any<CancellationToken>()).Returns(true);

    internal void ComCadastrosEmAnalise(int quantidade) =>
        Avaliacoes.ContarDaDesignacaoAsync(Destino.Id, Arg.Any<CancellationToken>()).Returns(quantidade);

    private VersaoConfiguracao VersaoCom(BancaDaEtapa banca)
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, _codecs, versao, Configuracao(banca));
        Processos.ObterVersaoDoProcessoAsync(ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _versoes.Add(versao);
        return versao;
    }

    private static ConfiguracaoPublicada Configuracao(BancaDaEtapa banca) => banca.Tipo.Papel == PapelDaBanca.ConfereEPedeReenvio
        ? BancaDePreAnaliseDeTeste.Configuracao(banca, BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Formulario))
        : BancaQueAvaliaCadastrosDeTeste.Configuracao(banca);

    private void PrepararLeituras()
    {
        DecidirAcesso(ResultadoDoAcesso.Permitido);
        Chamadas.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => [.. _chamadas]);
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => [.. _versoes]);
        Cifrador.CifrarAsync(Arg.Is<TextoSensivel>(texto => texto.ParaTexto() == Justificativa), Arg.Any<CancellationToken>()).Returns(Cifrada);
        Designacoes.ObterDaBancaAsync(Destino.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns(Destino);
        RetirarODestinoDoExercicio(emExercicio: Destino);
        Avaliacoes.ObterAtribuicoesVigentesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), _banca.Id, Arg.Any<CancellationToken>())
            .Returns(chamada => DaBanca(chamada).ToDictionary(cadastro => cadastro.Avaliacao.Id, cadastro => cadastro.Avaliacao.AtribuicaoVigenteId));
        Avaliacoes.ListarNaBancaAsync(Arg.Any<IReadOnlyCollection<Guid>>(), _banca.Id, Arg.Any<CancellationToken>())
            .Returns(chamada => [.. DaBanca(chamada).Reverse()]);
        Convocacoes.DasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            [.. _convocacoes.Where(convocacao => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(convocacao.InscricaoId))]);
        Preenchimentos.ListarSituacoesDasConvocacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            [.. _situacoes.Where(situacao => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(situacao.ConvocacaoId))]);
    }

    private IEnumerable<CadastroNaBanca> DaBanca(NSubstitute.Core.CallInfo chamada) =>
        _cadastros.Where(cadastro => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(cadastro.Avaliacao.Id));
}
