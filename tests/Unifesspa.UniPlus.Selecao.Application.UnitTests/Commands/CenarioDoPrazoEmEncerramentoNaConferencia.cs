namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

internal sealed class CenarioDoPrazoEmEncerramentoNaConferencia
{
    private static readonly DateTimeOffset InicioDaPrimeiraFase = new(2025, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FimPublicadoDaPrimeiraFase = new(2025, 12, 31, 0, 0, 0, TimeSpan.Zero);

    private readonly ServicosDoCongelamentoDeTeste _servicos;
    private readonly BaseDaRetificacao _base;

    private CenarioDoPrazoEmEncerramentoNaConferencia(ProcessoSeletivo processo, ServicosDoCongelamentoDeTeste servicos, BaseDaRetificacao baseDaRetificacao)
    {
        Processo = processo;
        _servicos = servicos;
        _base = baseDaRetificacao;
    }

    public ProcessoSeletivo Processo { get; }

    public async Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarComCadastroRecusadoAsync()
    {
        _servicos.ComUnidades(ResolvedorDeUnidadeDeTeste.Com());
        _servicos.Certames.ObterParaMutacaoAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns(CertameDivulgadoDeTeste.DaVersao(_base.VersaoVigente));
        _servicos.Repositorio.ObterVersoesAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns([_base.VersaoVigente]);
        return await _servicos.RetificarAsync(Processo.Id);
    }

    public static CenarioDoPrazoEmEncerramentoNaConferencia ComPrazoVencidoAEncerrar(int diasAMaisNoTermino)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Prazo em encerramento", out _);
        FaseCronograma posterior = FaseExistenteNaSegundaOrdem(processo.CronogramaFases.Single());
        FaseCronograma primeira = AcrescentarAFaseDoFormularioAntesDa(processo, posterior, FimPublicadoDaPrimeiraFase.AddDays(diasAMaisNoTermino));
        VersaoConfiguracao vigente = Publicar(processo);

        Result<EnvelopeReidratado> envelope = Envelope(processo, ComOFimPublicado(primeira), posterior);
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        ComAVersaoAtual(servicos, processo.Id, vigente, envelope);
        ComAsDuasFasesIniciadas(servicos, primeira, posterior);
        servicos.EncerramentosDePrazo.ListarPreenchimentosAsync(processo.Id, Arg.Any<string>(), FimPublicadoDaPrimeiraFase, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([Guid.CreateVersion7()]);

        return new(processo, servicos, new BaseDaRetificacao(vigente, PrecondicaoIfMatch.Curinga, "Prorrogação da habilitação", envelope));
    }

    public Task<CondicoesConferidas> ConferirComCicloNovoDeItemInexistenteAsync()
    {
        ConferenciaDasCondicoesDaRetificacao conferencia = new(_servicos.DadosDaExecucao(), _servicos.Comparacao, _servicos.Portarias());
        RetificacaoPeloDocumento origem = new(
            _base, ConfiguracaoDeTeste.SemAlteracoes, CiclosNovosDoPedido.Ler([new CicloNovoNoPedido("inexistente", null, "RESULTADO_PROVA", "PRELIMINAR")]).Value!);

        return conferencia.ConferirAsync(Processo, origem, new InstanteDoComando(Agora, DateOnly.FromDateTime(Agora.UtcDateTime)), CancellationToken.None);
    }

    private static FaseCronograma AcrescentarAFaseDoFormularioAntesDa(ProcessoSeletivo processo, FaseCronograma posterior, DateTimeOffset fim)
    {
        FaseCronograma primeira = FaseDoFormularioComFim(fim);
        Result definida = processo.DefinirCronogramaFases([primeira, posterior], [], new([]));
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);
        Result formulario = processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, primeira.Id, "Habilitação", FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao));
        formulario.IsSuccess.Should().BeTrue(formulario.Error?.Message);
        return primeira;
    }

    private static FaseCronograma FaseExistenteNaSegundaOrdem(FaseCronograma fase) => FaseCronograma.Criar(
        fase.Chave,
        OrigensDoTipoDeFaseDeTeste.Da(
            fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(2, fase.Inicio, fase.Fim, fase.UnidadeResponsavel),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(),
        [.. fase.BancasRequeridas]).Value!;

    private static FaseCronograma FaseDoFormularioComFim(DateTimeOffset fim) => FaseCronograma.Criar(
        ChaveLocal.Criar("habilitacao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, InicioDaPrimeiraFase, fim, UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static FaseCronograma ComOFimPublicado(FaseCronograma fase) => FaseCronograma.Reidratar(
        fase.Chave,
        fase.Id,
        OrigensDoTipoDeFaseDeTeste.Da(
            fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(fase.Ordem, fase.Inicio, FimPublicadoDaPrimeiraFase, fase.UnidadeResponsavel),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        [.. fase.BancasRequeridas]);

    private static Result<EnvelopeReidratado> Envelope(ProcessoSeletivo processo, FaseCronograma primeiraPublicada, FaseCronograma posterior)
    {
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComCronograma(
            ConfiguracaoPublicadaDeTeste.DoProcesso(processo), new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [primeiraPublicada, posterior]));

        return Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            configuracao, DadosDoEdital(), ProcessoSeletivoConformeBuilder.HashFixo, "America/Sao_Paulo", retificacao: null, conformidade: null,
            dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal))));
    }

    private static void ComAVersaoAtual(ServicosDoCongelamentoDeTeste servicos, Guid processoId, VersaoConfiguracao vigente, Result<EnvelopeReidratado> envelope)
    {
        CertameDivulgado divulgado = ApoioDoFormularioApresentado.Divulgado(processoId);
        servicos.Certames.ObterParaLeituraAsync(processoId, Arg.Any<CancellationToken>()).Returns(divulgado);
        servicos.Repositorio.ObterVersaoAtualAsync(processoId, Arg.Any<CancellationToken>()).Returns(vigente);
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(envelope);
        servicos.ComCodecs(codecs);
    }

    private static void ComAsDuasFasesIniciadas(ServicosDoCongelamentoDeTeste servicos, FaseCronograma primeira, FaseCronograma posterior) =>
        servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new FasesIniciadas(
            [new KeyValuePair<Guid, Guid?>(primeira.TipoFaseOrigemId, null), new KeyValuePair<Guid, Guid?>(posterior.TipoFaseOrigemId, null)]));
}
