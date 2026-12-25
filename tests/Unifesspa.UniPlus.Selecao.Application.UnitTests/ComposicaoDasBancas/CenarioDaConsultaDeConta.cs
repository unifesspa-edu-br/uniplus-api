namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using System.Text.Json;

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
/// O lugar da consulta de conta: um processo publicado com duas bancas, a unidade que a versão publicada declara para a
/// fase e as portas que o fluxo chama, todas substituídas. A permissão de designar vale só na unidade concedida.
/// </summary>
internal sealed class CenarioDaConsultaDeConta
{
    public const string CpfFicticio = "529.982.247-25";
    public const string CpfSoComDigitos = "52998224725";
    public const string EmissorDeQuemConsulta = "https://idp.exemplo/realms/unifesspa";
    public const string ContaDeQuemConsulta = "diogo.souza";

    private ConsultarContaParaDesignacaoQueryHandler? _handler;

    public Guid Processo { get; } = Guid.NewGuid();
    public Guid UnidadeConcedida { get; set; } = UnidadesDeTeste.Ceps.OrigemId;
    public (Guid Fase, Guid Banca) Primeira { get; private set; }
    public (Guid Fase, Guid Banca) Segunda { get; private set; }
    public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    public EnvelopeReidratado DocumentoPublicado { get; private set; } = null!;
    public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
    public IRegistroDaConsultaDeConta Registro { get; } = Substitute.For<IRegistroDaConsultaDeConta>();
    public ILimiteDeConsultasDeConta Limite { get; } = Substitute.For<ILimiteDeConsultasDeConta>();
    public IContasPorCpf Contas { get; } = Substitute.For<IContasPorCpf>();
    public DecisaoDeAcesso? DecisaoForcada { get; set; }
    public List<ResourceContext?> RecursosAvaliados { get; } = [];

    /// <summary>Quantas vezes o corpo das consultas deste cenário foi lido.</summary>
    public int LeiturasDoCorpo { get; private set; }

    /// <summary>A falha que a leitura do corpo lança, no lugar de entregar os bytes.</summary>
    public Exception? FalhaDaLeituraDoCorpo { get; set; }

    /// <summary>As chamadas às portas, na ordem em que aconteceram, depois de <see cref="AnotarAsChamadas"/>; a leitura do corpo entra sempre.</summary>
    public List<string> Chamadas { get; } = [];

    public ConsultarContaParaDesignacaoQueryHandler Handler => _handler!;

    public static async Task<CenarioDaConsultaDeConta> CriarAsync()
    {
        CenarioDaConsultaDeConta c = new();
        AcessoDaConsultaDeConta acesso = new(c.Verificador, await c.LerAsync().ConfigureAwait(false), c.Registro);
        c.PrepararPortas();
        c._handler = new(acesso, c.Limite, c.Contas, c.Registro);

        return c;
    }

    public ConsultarContaParaDesignacaoQuery Consulta(string? cpf = CpfFicticio, (Guid Fase, Guid Banca)? banca = null, Guid? etapa = null) =>
        ConsultaComCorpo(JsonSerializer.SerializeToUtf8Bytes(new { cpf }), banca, etapa);

    public ConsultarContaParaDesignacaoQuery ConsultaComCorpo(ReadOnlyMemory<byte> corpo, (Guid Fase, Guid Banca)? banca = null, Guid? etapa = null)
    {
        (Guid fase, Guid id) = banca ?? Primeira;
        return new(Processo, fase, etapa, id, LeitorDoCorpo(corpo));
    }

    private LeitorDoCorpoDaConsulta LeitorDoCorpo(ReadOnlyMemory<byte> corpo) => _ =>
    {
        LeiturasDoCorpo++;
        Chamadas.Add("corpo.ler");

        return FalhaDaLeituraDoCorpo is null ? Task.FromResult(corpo) : Task.FromException<ReadOnlyMemory<byte>>(FalhaDaLeituraDoCorpo);
    };

    /// <summary>Passa a anotar, numa só lista e na ordem, cada chamada às portas do fluxo.</summary>
    public void AnotarAsChamadas()
    {
        Processos.When(p => p.ObterVersaoAtualAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())).Do(_ => Chamadas.Add("versao.ler"));
        Verificador.When(v => v.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()))
            .Do(_ => Chamadas.Add("permissao.avaliar"));
        Limite.When(l => l.ReservarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())).Do(_ => Chamadas.Add("limite.reservar"));
        Registro.When(r => r.RegistrarInicioAsync(Arg.Any<RegistroDecisaoAcesso>(), Arg.Any<CancellationToken>())).Do(_ => Chamadas.Add("registro.inicio"));
        Contas.When(k => k.ObterAsync(Arg.Any<Cpf>(), Arg.Any<CancellationToken>())).Do(_ => Chamadas.Add("keycloak.obter"));
        Registro.When(r => r.RegistrarFinalAsync(Arg.Any<RegistroDecisaoAcesso>(), Arg.Any<SituacaoDaBuscaDeConta>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()))
            .Do(chamada => Chamadas.Add($"registro.final:{chamada.ArgAt<SituacaoDaBuscaDeConta>(1)}"));
    }

    public static EnvelopeReidratado DocumentoPublicadoNaUnidade(UnidadeResponsavelSnapshot unidade) => ProcessoNaUnidade(unidade).DocumentoPublicado;

    public Task<Result<ContaParaDesignacaoDto>> Consultar(ConsultarContaParaDesignacaoQuery consulta) =>
        Handler.Handle(consulta, CancellationToken.None);

    private async Task<LeituraDaDesignacao> LerAsync()
    {
        (EnvelopeReidratado documento, (Guid, Guid)[] bancas) = ProcessoNaUnidade(UnidadesDeTeste.Ceps);
        (DocumentoPublicado, Primeira, Segunda) = (documento, bancas[0], bancas[1]);
        VersaoConfiguracao? versao = await ApoioDoFormularioApresentado.MockComVersaoVigente(Processo, "{}")
            .ObterVersaoAtualAsync(Processo, CancellationToken.None).ConfigureAwait(false);
        Processos.ObterVersaoAtualAsync(default, default).ReturnsForAnyArgs(versao);
        Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(documento));

        return new(Processos, Codecs, Substitute.For<IInscricaoDoSujeitoNoProcesso>(), Substitute.For<IAtuacoesDaPessoaNasBancas>(),
            Substitute.For<ICadastroDaBancaRepository>());
    }

    private static (EnvelopeReidratado DocumentoPublicado, (Guid Fase, Guid Banca)[] Bancas) ProcessoNaUnidade(UnidadeResponsavelSnapshot unidade)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU",
            [BancasDeTeste.DaFase(TipoDeBanca.HomologacaoDasInscricoes, ChaveLocal.Criar("homologacao_2").Value!)], unidade, out _);
        EnvelopeReidratado documento = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);
        (Guid, Guid)[] bancas = [.. documento.Configuracao.Cronograma.CronogramaFases.SelectMany(f => f.BancasRequeridas.Select(b => (f.Id, b.Id)))];

        return (documento, bancas);
    }

    private void PrepararPortas()
    {
        Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Decidir(chamada.Arg<PermissionRequirement>(), chamada.ArgAt<ResourceContext?>(1)));
        Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new ConsultaReservada());
        Contas.ObterAsync(default!, default).ReturnsForAnyArgs(new ContaEncontrada(EmissorDeQuemConsulta, "conta-da-pessoa", "Maria de Souza", "maria@instituicao.test"));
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
