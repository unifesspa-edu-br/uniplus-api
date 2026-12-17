namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Chaves;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O lugar da consulta de conta: um processo publicado com duas bancas, a unidade que responde pelas fases e as portas
/// que o fluxo chama, todas substituídas. A permissão de designar vale só na unidade concedida.
/// </summary>
internal sealed class CenarioDaConsultaDeConta
{
    public const string CpfFicticio = "529.982.247-25";
    public const string CpfSoComDigitos = "52998224725";
    public const string EmissorDeQuemConsulta = "https://idp.exemplo/realms/unifesspa";
    public const string ContaDeQuemConsulta = "diogo.souza";

    private ConsultarContaParaDesignacaoQueryHandler? _handler;

    public Guid Processo { get; } = Guid.NewGuid();
    public Guid UnidadeConcedida { get; } = Guid.NewGuid();
    public Guid UnidadeQueResponde { get; set; }
    public (Guid Fase, Guid Banca) Primeira { get; private set; }
    public (Guid Fase, Guid Banca) Segunda { get; private set; }
    public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    public IUnidadeDaFaseNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    public IRegistroDaConsultaDeConta Registro { get; } = Substitute.For<IRegistroDaConsultaDeConta>();
    public ILimiteDeConsultasDeConta Limite { get; } = Substitute.For<ILimiteDeConsultasDeConta>();
    public IContasPorCpf Contas { get; } = Substitute.For<IContasPorCpf>();
    public DecisaoDeAcesso? DecisaoForcada { get; set; }
    public List<ResourceContext?> RecursosAvaliados { get; } = [];

    public ConsultarContaParaDesignacaoQueryHandler Handler => _handler!;

    public static async Task<CenarioDaConsultaDeConta> CriarAsync()
    {
        CenarioDaConsultaDeConta c = new();
        c.UnidadeQueResponde = c.UnidadeConcedida;
        AcessoDaConsultaDeConta acesso = new(c.Verificador, c.Fases, await c.LerAsync().ConfigureAwait(false), c.Registro);
        c.PrepararPortas();
        c._handler = new(acesso, c.Limite, c.Contas, c.Registro);

        return c;
    }

    public ConsultarContaParaDesignacaoQuery Consulta(string? cpf = CpfFicticio, (Guid Fase, Guid Banca)? banca = null, Guid? etapa = null)
    {
        (Guid fase, Guid id) = banca ?? Primeira;
        return new(Processo, fase, etapa, id, cpf);
    }

    public Task<Result<ContaParaDesignacaoDto>> Consultar(ConsultarContaParaDesignacaoQuery consulta) =>
        Handler.Handle(consulta, CancellationToken.None);

    private async Task<LeituraDaDesignacao> LerAsync()
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU",
            [BancasDeTeste.DaFase(TipoDeBanca.HomologacaoDasInscricoes, ChaveLocal.Criar("homologacao_2").Value!)], out _);
        EnvelopeReidratado envelope = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);
        (Guid, Guid)[] bancas = [.. envelope.Configuracao.Cronograma.CronogramaFases.SelectMany(f => f.BancasRequeridas.Select(b => (f.Id, b.Id)))];
        (Primeira, Segunda) = (bancas[0], bancas[1]);
        VersaoConfiguracao? versao = await ApoioDoFormularioApresentado.MockComVersaoVigente(Processo, "{}")
            .ObterVersaoAtualAsync(Processo, CancellationToken.None).ConfigureAwait(false);
        processos.ObterVersaoAtualAsync(default, default).ReturnsForAnyArgs(versao);
        codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(envelope));

        return new(processos, codecs, Substitute.For<IInscricaoDoSujeitoNoProcesso>(), Substitute.For<IAtuacoesDaPessoaNasBancas>());
    }

    private void PrepararPortas()
    {
        Fases.DaFaseAsync(Processo, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => new UnidadeDaFase(chamada.ArgAt<Guid>(1), UnidadeQueResponde));
        Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Decidir(chamada.Arg<PermissionRequirement>(), chamada.ArgAt<ResourceContext?>(1)));
        Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new ConsultaReservada());
        Contas.ObterAsync(default!, default).ReturnsForAnyArgs(new ContaEncontrada(EmissorDeQuemConsulta, "conta-da-pessoa", "Maria de Souza"));
    }

    // A permissão vale na unidade concedida: sem o lugar resolvido o recurso não leva unidade nem banca e é negado.
    private DecisaoDeAcesso Decidir(PermissionRequirement requisito, ResourceContext? recurso)
    {
        RecursosAvaliados.Add(recurso);
        if (DecisaoForcada is not null)
        {
            return DecisaoForcada;
        }

        bool naUnidadeConcedida = recurso?.ResourceId is not null && recurso.UnidadeProprietariaId == UnidadeConcedida;

        return DecisaoDeAcessoDeTeste.Tomada(naUnidadeConcedida ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado, requisito, recurso);
    }
}
