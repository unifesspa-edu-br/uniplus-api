namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O cadastro livre de uma banca em que quem avalia escolhe, e a pessoa designada que o assume. A versão que a chamada segue é anterior à
/// vigente. Cada teste altera só a condição que quer conferir.
/// </summary>
internal sealed class CenarioDaAssuncaoDeTeste
{
    internal static readonly PessoaDaBanca Pessoa = new("emissor-de-teste", "avaliadora");
    internal static readonly DateTimeOffset Instante = DivulgacaoDeTeste.DentroDoPeriodo;
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly VersaoConfiguracao _versaoDaChamada;
    private readonly BancaDaEtapa _banca;
    private readonly CadastroNaBanca _cadastro;

    internal CenarioDaAssuncaoDeTeste(BancaDaEtapa? naVersaoDaChamada = null, ConfiguracaoPublicada? daChamada = null)
    {
        _banca = naVersaoDaChamada ?? BancaQueAvaliaCadastrosDeTeste.Criar(limite: 2);
        _versaoDaChamada = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        VersaoVigente = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        Ato = new(VersaoVigente.Id, new UnidadeDaFase(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId), Guid.CreateVersion7(),
            VinculosDaBanca.From(Guid.CreateVersion7(), _banca.Id, Guid.CreateVersion7(), VersaoVigente.Id).Value!);
        Designacao = DesignacaoNaBanca.Criar(_banca.Id, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, _processoId, _versaoDaChamada.Id),
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), _banca.Id, _banca.Id, Instante);
        _cadastro = new(AvaliacaoDaConvocacao.Do(encaminhamento), _versaoDaChamada.Id, encaminhamento.ChamadaId,
            encaminhamento.ConvocacaoId, encaminhamento.InscricaoId);
        Momento = new(_cadastro);
        PrepararQuemAssume();
        PrepararLeituras(daChamada ?? BancaQueAvaliaCadastrosDeTeste.Configuracao(_banca));
    }

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal ICadastrosDaBancaReader Reader { get; } = Substitute.For<ICadastrosDaBancaReader>();
    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
    internal TimeProvider Relogio { get; } = Substitute.For<TimeProvider>();
    internal VersaoConfiguracao VersaoVigente { get; }
    internal AtoAutorizadoDaBanca Ato { get; }
    internal DesignacaoNaBanca Designacao { get; }
    internal AvaliacaoDaConvocacao Avaliacao => _cadastro.Avaliacao;
    internal MomentoDeAssumirDeTeste Momento { get; }
    internal Guid ProcessoId => _processoId;

    internal Task<Result<CadastroAssumidoDto>> AssumirAsync()
    {
        ConferenciaDaAssuncao conferencia = new(Processos,
            new BuscaDoCadastroSobTrava(Avaliacoes, new ConfiguracaoVigenteDoProcesso(Processos, _codecs)), Avaliacoes,
            Momento.Conferencia(Processos, _codecs), new(Reader, Designacoes));
        return AssumirCadastroCommandHandler.Handle(new(_processoId, Ato, Avaliacao.Id), new(Processos, Composicoes, Designacoes, Avaliacoes),
            new(new(Verificador, Designacoes), conferencia, Avaliacoes, Unidade), new AutoriaDoAto(_usuario, Relogio), CancellationToken.None);
    }

    internal void DecidirAcesso(ResultadoDoAcesso resultado) =>
        Verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));

    internal void EntrarEmVigorOutraVersao() => DefinirVigente(DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId));

    internal void DefinirVigente(VersaoConfiguracao? versao) =>
        Processos.ObterVersaoVigenteAsync(_processoId, Instante, Arg.Any<CancellationToken>()).Returns(versao);

    internal void RetirarOCadastroDaBanca() =>
        Avaliacoes.ObterNaBancaAsync(Avaliacao.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns((CadastroNaBanca?)null);

    internal void EntregarAOutraPessoa() => Avaliacao.Assumir(DesignacaoNaBanca.Criar(_banca.Id, new PessoaDaBanca("emissor-de-teste", "outra"),
        TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante), Instante);

    internal void ComCadastrosEmAnalise(int quantidade) =>
        Avaliacoes.ContarDaDesignacaoAsync(Designacao.Id, Arg.Any<CancellationToken>()).Returns(quantidade);

    /// <summary>O fim do período de envio da chamada do cadastro; sem chamar, ele terminou na véspera.</summary>
    internal void EncerrarOEnvioEm(DateTimeOffset fim) => Momento.PublicarChamada(_processoId, fim);

    internal void TornarIlegivelAVersaoDaChamada() =>
        Processos.ObterVersaoDoProcessoAsync(_processoId, _versaoDaChamada.Id, Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);

    private void PrepararQuemAssume()
    {
        _usuario.Issuer.Returns(Pessoa.Emissor);
        _usuario.UserId.Returns(Pessoa.ContaId);
        Relogio.GetUtcNow().Returns(Instante);
    }

    private void PrepararLeituras(ConfiguracaoPublicada daChamada)
    {
        DecidirAcesso(ResultadoDoAcesso.Permitido);
        DefinirVigente(VersaoVigente);
        DivulgacaoDeTeste.ConfigurarVersao(Processos, _codecs, _versaoDaChamada, daChamada);
        Processos.ObterVersaoDoProcessoAsync(_processoId, _versaoDaChamada.Id, Arg.Any<CancellationToken>()).Returns(_versaoDaChamada);
        Processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns([_versaoDaChamada, VersaoVigente]);
        EncerrarOEnvioEm(Instante.AddDays(-1));
        Designacoes.ObterEmExercicioAsync(_banca.Id, Pessoa, Instante, Arg.Any<CancellationToken>()).Returns(Designacao);
        Avaliacoes.ObterNaBancaAsync(Avaliacao.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns(_cadastro);
    }
}
