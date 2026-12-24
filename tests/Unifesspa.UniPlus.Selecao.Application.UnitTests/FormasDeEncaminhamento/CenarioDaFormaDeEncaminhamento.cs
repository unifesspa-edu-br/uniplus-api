namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um processo publicado com as bancas dadas, uma pessoa com todas as permissões na unidade da fase e as definições em memória.</summary>
internal sealed class CenarioDaFormaDeEncaminhamento
{
    internal static readonly DateTimeOffset Agora = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    internal CenarioDaFormaDeEncaminhamento(ConfiguracaoComBancasDeTeste bancas, Guid? processoId = null)
    {
        ProcessoId = processoId ?? Guid.CreateVersion7();
        ConfiguracaoPublicada configuracao = bancas.Configuracao();
        FaseId = configuracao.Cronograma.CronogramaFases.Single().Id;
        Formas = new(Roteiro);
        PrepararVersao(configuracao);
        PrepararAcesso(configuracao);
        Analises = new(new ConfiguracaoVigenteDoProcesso(Processos, Codecs), new RelogioFixo(Agora));
    }

    internal Guid ProcessoId { get; }

    internal Guid FaseId { get; }

    /// <summary>As operações no banco que o teste acompanha, na ordem em que aconteceram.</summary>
    internal List<string> Roteiro { get; } = [];

    internal IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();

    internal IUnidadeDaFaseNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();

    internal IUnidadeDasBancasNaVersaoVigente DasBancas { get; } = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    internal IRegistroCodecsEnvelope Codecs { get; private set; } = null!;

    internal FormasDeEncaminhamentoEmMemoria Formas { get; }

    internal AnalisesNaVersaoVigente Analises { get; }

    internal Task<Result<AnalisesComBancasDto>> Listar(Guid? faseId = null) =>
        new ListarAnalisesComBancasQueryHandler(Acesso, Fases, Analises, Formas).Handle(new(ProcessoId, faseId ?? FaseId), CancellationToken.None);

    internal Task<Result<FormaDeEncaminhamentoLidaDto>> Obter(Guid banca, Guid? etapaId = null, Guid? faseId = null) =>
        new ObterFormaDeEncaminhamentoQueryHandler(Acesso, DasBancas, Analises, Formas)
            .Handle(new(new(ProcessoId, faseId ?? FaseId, etapaId, banca)), CancellationToken.None);

    internal Task<Result<FormaDeEncaminhamentoLidaDto>> Definir(
        Guid banca, FormaDeEncaminhamento? forma, PrecondicaoIfMatch lida, Guid? etapaId = null) =>
        new DefinirFormaDeEncaminhamentoCommandHandler(Acesso, DasBancas, Processos, Analises, Formas, Autoria(), Unidade())
            .Handle(new(new(ProcessoId, FaseId, etapaId, banca), forma, lida), CancellationToken.None);

    internal bool ConsultouAcesso() => Acesso.ReceivedCalls().Any(static chamada => chamada.GetMethodInfo().Name == nameof(IVerificadorDeAcesso.ExigirAsync));

    internal void Responder(PermissaoSelecao permissao, ResultadoDoAcesso resultado)
    {
        Acesso.ExigirAsync(permissao.Requisito, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>()).Returns(resultado);
        Acesso.PodeAsync(permissao.Requisito, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>()).Returns(resultado);
    }

    /// <summary>Registra as definições dadas, uma por dia, na ordem.</summary>
    internal void Definir(Guid banca, params FormaDeEncaminhamento[] formas)
    {
        FormaEmVigor emVigor = FormaEmVigor.SemDefinicao;
        foreach (FormaDeEncaminhamento forma in formas)
        {
            DefinicaoDaFormaDeEncaminhamento definicao = DefinicaoDaFormaDeEncaminhamento.Registrar(
                ProcessoId, banca, emVigor, forma, new PessoaDaBanca("emissor", "conta", "Rebeca de Teste"), Agora.AddDays(emVigor.Revisao - 10));
            Formas.Definicoes.Add(definicao);
            emVigor = definicao.ComoFormaEmVigor();
        }
    }

    private static AutoriaDoAto Autoria()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns("emissor");
        usuario.UserId.Returns("conta");
        usuario.NomeCompleto.Returns("Rebeca de Teste");
        return new(usuario, new RelogioFixo(Agora));
    }

    private IUnitOfWork Unidade()
    {
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(1).AndDoes(_ => Roteiro.Add("salva"));
        return unidade;
    }

    private void PrepararVersao(ConfiguracaoPublicada configuracao)
    {
        EnvelopeReidratado modelo = ApoioDoFormularioApresentado.EnvelopeCom();
        Codecs = ApoioDoFormularioApresentado.RegistroReidratando(new(
            configuracao, modelo.Dados, modelo.HashDocumento, modelo.FusoHorario, modelo.Retificacao, modelo.Conformidade, modelo.DadosDeCatalogo));
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            ProcessoId, new DocumentoCongelado("{}"u8.ToArray(), ApoioDoFormularioApresentado.VersaoCorrenteReconhecida, "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "conta", Agora.AddDays(-30));
        Processos.TravarParaLeituraAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask).AndDoes(_ => Roteiro.Add("trava o processo"));
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(versao).AndDoes(_ => Roteiro.Add("lê a versão vigente"));
    }

    private void PrepararAcesso(ConfiguracaoPublicada configuracao)
    {
        UnidadeDaFase daFase = new(FaseId, Guid.CreateVersion7());
        Fases.DaFaseAsync(ProcessoId, FaseId, Arg.Any<CancellationToken>()).Returns(daFase);
        DasBancas.DaFaseAsync(ProcessoId, FaseId, Arg.Any<CancellationToken>()).Returns(daFase);
        foreach (EtapaProcesso etapa in configuracao.Avaliacao.Etapas)
        {
            DasBancas.DaEtapaAsync(ProcessoId, etapa.Id, Arg.Any<CancellationToken>()).Returns(daFase);
        }

        Responder(PermissaoSelecao.BancasConsultar, ResultadoDoAcesso.Permitido);
        Responder(PermissaoSelecao.BancasDesignar, ResultadoDoAcesso.Permitido);
    }
}
