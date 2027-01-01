namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As operações sobre a composição de uma banca, pelo nome delas. Sem <see cref="ComComposicao"/>, a banca não está no processo; sem
/// <see cref="MirarNoQueExiste"/>, a operação aponta uma designação ou uma substituição que a banca não tem.
/// </summary>
internal sealed class CenarioDasOperacoesDaComposicao(Guid? banca = null)
{
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade");

    private readonly DateTimeOffset _agora = DateTimeOffset.UtcNow;
    private readonly ICifradorDeTextoSensivel _cifrador = Substitute.For<ICifradorDeTextoSensivel>();
    private Guid _designacao = Guid.NewGuid();
    private Guid _substituida = Guid.NewGuid();
    private Guid _substituta = Guid.NewGuid();
    private Guid _substituicao = Guid.NewGuid();

    internal Guid Processo { get; } = Guid.NewGuid();
    internal Guid Fase { get; } = Guid.NewGuid();
    internal Guid Etapa { get; } = Guid.NewGuid();
    internal Guid Banca { get; } = banca ?? Guid.NewGuid();
    internal Guid Unidade { get; } = Guid.NewGuid();
    internal IUnidadeDasBancasNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
    internal IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal IComposicaoDaBancaRepository Repositorio { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();
    internal IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();
    internal PortariasDeTeste Portarias { get; } = new();

    private ComposicaoDaBancaSobTrava SobTrava => AberturaDaComposicaoDeTeste.Montar(Acesso, Fases, Repositorio, Cadastros);

    private IntegrantesNaComposicaoHandler Integrantes =>
        new(SobTrava, Repositorio, Substitute.For<IInscricaoDoSujeitoNoProcesso>(),
            AberturaDaComposicaoDeTeste.LeituraSemDados(), Portarias.Escolhas, UnidadeDeTrabalho);

    internal static string NaoEncontradoDa(string operacao) => operacao switch
    {
        "retirar" or "revogar" => ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada,
        "antecipar" => ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada,
        _ => ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada,
    };

    internal void PermitirNaFase()
    {
        Fases.DaFaseAsync(Processo, Fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(Fase, Unidade));
        Acesso.ExigirAsync(default!, default!, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
    }

    /// <summary>Permite as operações na fase e na etapa.</summary>
    internal void Permitir()
    {
        PermitirNaFase();
        Fases.DaEtapaAsync(Processo, Etapa, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(Fase, Unidade));
    }

    internal void EncerrarABanca() => Cadastros.ListarEncerradasAsync(
            Processo, Arg.Is<IReadOnlyCollection<Guid>>(pedidas => pedidas.SequenceEqual(new[] { Banca })), Arg.Any<CancellationToken>())
        .Returns(new HashSet<Guid> { Banca });

    /// <summary>
    /// Dá à banca a presidência e a vice-presidência designadas, uma pessoa em montagem e, quando pedida, uma substituição em curso.
    /// </summary>
    internal ComposicaoDaBanca ComComposicao(bool comSubstituicao = false)
    {
        DesignacaoNaBanca presidencia = Designada(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designada(FuncaoNaBanca.VicePresidencia);
        SubstituicaoNaBanca[] substituicoes = comSubstituicao ? [Substituicao(presidencia, vice)] : [];
        ComposicaoDaBanca composicao = new(Banca, [presidencia, vice, EmMontagem(FuncaoNaBanca.Integrante)], substituicoes);
        Repositorio.ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default).ReturnsForAnyArgs(composicao);
        Repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default).ReturnsForAnyArgs(composicao);
        return composicao;
    }

    /// <summary>Aponta cada operação para uma designação ou substituição da composição que ela pode mudar.</summary>
    internal void MirarNoQueExiste(string operacao, ComposicaoDaBanca composicao)
    {
        DesignacaoNaBanca presidencia = composicao.Designacoes.Single(static linha => linha.FuncaoNaBanca == FuncaoNaBanca.Presidencia);
        _designacao = operacao == "retirar" ? composicao.EmMontagem.Single().Id : presidencia.Id;
        _substituida = presidencia.Id;
        _substituta = composicao.Designacoes.Single(static linha => linha.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia).Id;
        _substituicao = composicao.Substituicoes.Select(static substituicao => substituicao.Id).SingleOrDefault();
    }

    internal Task<Result> Retirar(Guid? etapa) =>
        Integrantes.Handle(new RetirarIntegranteDaComposicaoCommand(Processo, Fase, etapa, Banca, _designacao), CancellationToken.None);

    /// <summary>Faz a operação e devolve os códigos das recusas, na ordem; vazio quando ela é aceita.</summary>
    internal async Task<string[]> RecusasAsync(string operacao, Guid? etapa) =>
        [.. (await FazerAsync(operacao, etapa)).Select(static erro => erro.Error.Code)];

    /// <summary>Faz a operação e devolve o código da primeira recusa; nulo quando ela é aceita.</summary>
    internal async Task<string?> Executar(string operacao, Guid? etapa) => (await RecusasAsync(operacao, etapa)).FirstOrDefault();

    private Task<IReadOnlyList<FieldError>> FazerAsync(string operacao, Guid? etapa) => operacao switch
    {
        "incluir" => ErrosDe(Incluir(etapa)),
        "retirar" => ErrosDe(Retirar(etapa)),
        "obter" => ErrosDe(Obter(etapa)),
        "confirmar" => ErrosDe(Confirmar(etapa)),
        "substituir" => ErrosDe(Substituir(etapa)),
        "revogar" => ErrosDe(Revogar(etapa)),
        "antecipar" => ErrosDe(Antecipar(etapa)),
        _ => throw new ArgumentOutOfRangeException(nameof(operacao), operacao, null),
    };

    private static async Task<IReadOnlyList<FieldError>> ErrosDe(Task<Result> resultado) => (await resultado).Errors;

    private static async Task<IReadOnlyList<FieldError>> ErrosDe<T>(Task<Result<T>> resultado) => (await resultado).Errors;

    private Task<Result<Guid>> Incluir(Guid? etapa) =>
        Integrantes.Handle(new IncluirIntegranteNaComposicaoCommand(Processo, Fase, etapa, Banca, PessoaEscolhida(),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, _agora, null), CancellationToken.None);

    private Task<Result<ComposicaoDaBancaDto>> Obter(Guid? etapa) => ObterComposicaoDaBancaQueryHandler.Handle(
        new(Processo, Fase, etapa, Banca), Acesso, Fases, Repositorio, Portarias.Portarias, TimeProvider.System, CancellationToken.None);

    private async Task<Result> Revogar(Guid? etapa) =>
        (await new RevogacaoDaDesignacaoNaBancaHandler(SobTrava, Usuario(), TimeProvider.System, UnidadeDeTrabalho)
            .Handle(new(Processo, Fase, etapa, Banca, _designacao), CancellationToken.None)).Resposta;

    private async Task<Result> Antecipar(Guid? etapa) =>
        (await new AntecipacaoDoFimDaSubstituicaoHandler(SobTrava, TimeProvider.System, UnidadeDeTrabalho)
            .Handle(new(Processo, Fase, etapa, Banca, _substituicao), CancellationToken.None)).Resposta;

    private async Task<Result> Confirmar(Guid? etapa) =>
        (await new ConfirmacaoDaComposicaoHandler(SobTrava, AberturaDaComposicaoDeTeste.LeituraSemDados(), Portarias.Portarias, Autoria(), UnidadeDeTrabalho)
            .Handle(new(Processo, Fase, etapa, Banca), CancellationToken.None)).Resposta;

    private async Task<Result<Guid>> Substituir(Guid? etapa)
    {
        LeituraDaDesignacao leitura = AberturaDaComposicaoDeTeste.LeituraSemDados();
        IAtuacoesDaPessoaNasBancas emOutrasBancas = Substitute.For<IAtuacoesDaPessoaNasBancas>();
        emOutrasBancas.ObterEmOutrasBancasAsync(default, default, default!, default!, default).ReturnsForAnyArgs([]);
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(TextoSensivelCifrado.Reidratar([1]));
        CenarioDaBancaQueJulga recursos = CenarioDaBancaQueJulga.DeUmaChamada();
        ImpedimentoDaSubstituta impedimento = new(recursos.Julgamentos, recursos.Montagem);
        RegistroDaSubstituicaoNaBancaHandler handler = new(SobTrava, Repositorio,
            new SubstituicaoComDesignacaoExistente(new(emOutrasBancas, leitura), _cifrador, Autoria(), Portarias.Escolhas, impedimento),
            new SubstituicaoComSuplenteDaPortaria(leitura, Autoria(), _cifrador, Portarias.Escolhas, impedimento), UnidadeDeTrabalho);
        return (await handler.Handle(new RegistrarSubstituicaoNaBancaCommand(Processo, Fase, etapa, Banca, _substituida,
            new SubstitutaIndicada(_substituta, null), new DadosDaSubstituicao(_agora, _agora.AddDays(5), "motivo fictício")), CancellationToken.None)).Resposta;
    }

    private Guid PessoaEscolhida() => Portarias.ComPessoa(Processo, "conta", [Guid.NewGuid()]).Pessoa.Id;

    private static AutoriaDoAto Autoria() => new(Usuario(), TimeProvider.System);

    private static IUserContext Usuario()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(Autora.Emissor);
        usuario.UserId.Returns(Autora.ContaId);
        return usuario;
    }

    private DesignacaoNaBanca EmMontagem(FuncaoNaBanca funcao) => DesignacaoNaBanca.Criar(
        Banca, new("emissor", funcao.ToString()), TitularidadeNaBanca.Titular, funcao, _agora.AddDays(-1), _agora.AddDays(30));

    private DesignacaoNaBanca Designada(FuncaoNaBanca funcao)
    {
        DesignacaoNaBanca designacao = EmMontagem(funcao);
        Guid portaria = Portarias.ComPessoa(Processo, funcao.ToString(), [Guid.NewGuid()]).Portaria.Id;
        designacao.Designar(portaria, Guid.NewGuid(), Autora, _agora.AddDays(-1));
        return designacao;
    }

    private SubstituicaoNaBanca Substituicao(DesignacaoNaBanca presidencia, DesignacaoNaBanca vice) => SubstituicaoNaBanca.Criar(
        Banca, presidencia.Id, vice.Id, PeriodoDaSubstituicao.Criar(_agora.AddHours(-1), _agora.AddHours(1)), Autora,
        TextoSensivelCifrado.Reidratar([1]), _agora.AddHours(-1));
}
