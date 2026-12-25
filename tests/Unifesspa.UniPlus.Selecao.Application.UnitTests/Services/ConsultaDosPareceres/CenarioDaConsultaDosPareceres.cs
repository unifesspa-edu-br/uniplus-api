namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;
using Unifesspa.UniPlus.Testes.Compartilhado;

using DocumentoCongelado = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado;

/// <summary>
/// O cálculo de <see cref="CenarioDoParecerDaClassificacao"/> como a banca o consulta, num edital que elimina por nota abaixo de 400 na
/// Redação e por falta, com três modalidades. O número de cada inscrição segue a ordem inversa da lista de pessoas. O edital publicado permite
/// mostrar o nome.
/// </summary>
internal sealed class CenarioDaConsultaDosPareceres
{
    private readonly ILeitorDasInscricoesNoCalculo _leitor = Substitute.For<ILeitorDasInscricoesNoCalculo>();
    private static readonly HashSet<CausaDaEliminacao> NenhumaCausa = [];
    private DecisoesDeAcessoDeTeste _pessoa = null!;

    internal CenarioDoParecerDaClassificacao Parecer { get; private init; } = null!;
    internal IVerificadorDeAcesso Acesso => _pessoa.Verificador;

    /// <summary>Onde a consulta guarda o que decidiu mostrar, para a escrita da resposta.</summary>
    internal IDecisoesDaRequisicao Decisoes { get; set; } = Substitute.For<IDecisoesDaRequisicao>();

    private (IProcessoSeletivoRepository Processos, IRegistroCodecsEnvelope Codecs) _versoesDoNome;

    /// <summary>A classificação do nome em cada versão publicada do processo; nula na versão que não o pede.</summary>
    internal void PublicarONomeComo(params string?[] classificacoes) =>
        _versoesDoNome = VersoesDoNomeDeTeste.ProcessoComNome(Parecer.ProcessoId, classificacoes);

    internal static string Nome(int pessoa) => PersonasDeTeste.Candidatas[pessoa % PersonasDeTeste.Candidatas.Count].Nome;

    internal static async Task<CenarioDaConsultaDosPareceres> CriarAsync()
    {
        CenarioDaConsultaDosPareceres cenario = new() { Parecer = await CenarioDoParecerDaClassificacao.CriarAsync() };
        await cenario.PublicarComRegrasDeEliminacaoAsync();
        cenario.LerDoCalculo();
        cenario.PublicarONomeComo("IDENTIFICADOR");
        cenario.Alcancar(cenario.Parecer.Pessoas);
        cenario.ComPareceres();
        cenario.Entrar(new DecisoesDeAcessoDeTeste("banca", PermissaoSelecao.InscricoesEmitirParecerDeClassificacao).DesignadaA(cenario.Parecer.Ato.Vinculos.BancaId));
        return cenario;
    }

    /// <summary>
    /// O mesmo motivo escolhido na versão vigente e, com outra descrição, numa versão seguinte; na vigente, também numa etapa, com uma terceira.
    /// </summary>
    /// <returns>O motivo, e a versão seguinte, para a qual se pode registrar um cálculo.</returns>
    internal async Task<(Guid MotivoId, Guid OutraVersaoId)> EscolherDeNovoComOutraDescricaoAsync()
    {
        LugarDaDecisao fase = LugarDaDecisao.DaFase(Parecer.Fase.TipoFaseOrigemId);
        VersaoConfiguracao seguinte = await SucederAsync();
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(
            TipoMotivoDeDecisao.Classificacao.Codigo(), "REESCRITO", "Descrição inicial", null, SentidoDoMotivo.Favoravel)).Value!;
        Oferecer(Parecer.Vigente.NumeroDaVersao, Escolha(origem, fase, 1, "Descrição da versão vigente"),
            Escolha(origem, LugarDaDecisao.DaEtapa(Parecer.Etapa.Id), 1, "Descrição da etapa"));
        Oferecer(seguinte.NumeroVersao, Escolha(origem, fase, seguinte.NumeroVersao, "Descrição da versão seguinte"));
        return (origem.Id, seguinte.Id);
    }

    private void Oferecer(int versao, params MotivoDeDecisaoDoProcesso[] escolhas) =>
        Parecer.Motivos.ListarDaVersaoPublicadaAsync(Parecer.ProcessoId, versao, Arg.Any<CancellationToken>()).Returns(escolhas);

    private MotivoDeDecisaoDoProcesso Escolha(MotivoDeDecisao origem, LugarDaDecisao lugar, int versao, string descricao)
    {
        origem.Atualizar(descricao).IsSuccess.Should().BeTrue();
        return MotivoDeDecisaoDoProcesso.Copiar(Parecer.ProcessoId, lugar, origem, versao, null);
    }

    // Com a mesma configuração da vigente, que continua a valer para o ato da banca.
    private async Task<VersaoConfiguracao> SucederAsync()
    {
        VersaoConfiguracao vigente = await VersaoVigenteAsync();
        VersaoConfiguracao seguinte = VersaoConfiguracao.Suceder(vigente,
            new DocumentoCongelado([2], CenarioDosProdutosPrevistos.Versao, "canonical-json/sha256@v1", new string('b', 64)),
            Guid.CreateVersion7(), "conta-ficticia", CenarioDoParecerDaClassificacao.Instante);
        Result<EnvelopeReidratado> lido = Parecer.Codecs.Reidratar(vigente);
        Parecer.Codecs.Reidratar(seguinte).Returns(lido);
        Parecer.Processos.ObterVersaoDoProcessoAsync(Parecer.ProcessoId, seguinte.Id, Arg.Any<CancellationToken>()).Returns(seguinte);
        return seguinte;
    }

    private async Task<VersaoConfiguracao> VersaoVigenteAsync() =>
        (await Parecer.Processos.ObterVersaoVigenteAsync(Parecer.ProcessoId, CenarioDoParecerDaClassificacao.Instante, default))!;

    internal static async Task<CenarioDaConsultaDosPareceres> CriarComPareceresAsync()
    {
        CenarioDaConsultaDosPareceres c = await CriarAsync();
        CalculoDaClassificacao anterior = c.Parecer.NovoCalculo(
            ResultadosDaClassificacaoDeTeste.Concluida(c.Parecer.Pessoas[..6]));
        c.ComPareceres(c.Parecer.ParecerAnterior(anterior, 0),
            c.Parecer.ParecerAnterior(c.Parecer.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["4.2"], CenarioDoParecerDaClassificacao.Texto));
        return c;
    }

    internal void Entrar(DecisoesDeAcessoDeTeste pessoa) => _pessoa = pessoa;

    /// <summary>Só estas inscrições estão na competência da banca.</summary>
    internal void Alcancar(params Guid[] inscricoes) =>
        Parecer.Inscricoes.ObterResumosAsync(Parecer.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns(c => [.. c.Arg<IReadOnlyList<Guid>>().Intersect(inscricoes).Select(id => Resumo(id, c.Arg<DadosPessoaisLidosNaListagem>().Nome))]);

    internal string Numero(int pessoa) => $"{Parecer.Pessoas.Length - pessoa:000000}";

    internal void ComPareceres(params ParecerVigenteDaClassificacao[] vigentes)
    {
        Parecer.ComVigentes(vigentes);
        Parecer.Pareceres.ListarAvaliadasAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(vigentes.ToDictionary(static vigente => vigente.Parecer.InscricaoId, static vigente => vigente.Avaliada));
    }

    internal PedidoDeConsulta Pedido(FiltroDosPareceres? filtro = null, int limite = 50, (string SortKey, Guid Id)? apos = null) => new(
        Parecer.ProcessoId, Parecer.Ato, Parecer.Calculo.Id, filtro ?? new(null, null, null),
        new(apos?.Id, apos?.SortKey, limite, PaginationDirection.Next));

    internal PedidoDeReleitura PedidoDaReleitura(int pessoa) => new(Parecer.ProcessoId, Parecer.Ato, Parecer.Calculo.Id, Parecer.Pessoas[pessoa]);

    internal ConsultaDosPareceresDaClassificacao Consulta() => new(Abertura(), Inscricoes(), Detalhes(), null!, Projetor(),
        new PaginadorEmMemoria(), new LeituraDireta());

    internal ReleituraDoParecer Releitura() => new(
        Abertura(), Inscricoes(), Detalhes(), Parecer.Pareceres, Projetor(), new LeituraDireta(), Parecer.Cifrador);

    internal Task<PareceresDoCalculo> SituacaoAsync(bool publicado = false) =>
        DoCalculo().ObterAsync(Parecer.ProcessoId, Parecer.Calculo.Id, Parecer.Ato, Parecer.Vigente, publicado, default);

    /// <summary>Todos os resultados da classificação que a fase da banca publica.</summary>
    internal Task<Result<IReadOnlyList<SituacaoDosPareceresDto>>> ResultadosDaFaseAsync() =>
        new SituacaoDosResultadosDaBanca(Parecer.Ocorrencias(), Parecer.Ultimos, Parecer.Motivos, DoCalculo())
            .ListarAsync(Parecer.ProcessoId, Parecer.Ato, Parecer.Vigente, default);

    private SituacaoDosPareceresDoCalculo DoCalculo() =>
        new(Parecer.Calculos, Parecer.ConferenciaDoCalculo(), Parecer.ConferenciaDoCalculoDaBanca(), Inscricoes(), Detalhes());

    private ProjetorDosPareceres Projetor() => new(new ProjetorDeItens(Acesso, Decisoes), new AcessoAsInscricoesExibidas(Acesso),
        _versoesDoNome.Processos, _versoesDoNome.Codecs, Parecer.Inscricoes);

    private ConfiguracaoVigenteDoProcesso Configuracoes() => new(Parecer.Processos, Parecer.Codecs);

    private AberturaDaConsulta Abertura() =>
        new(Configuracoes(), Parecer.Calculos, Parecer.ConferenciaDoCalculoDaBanca(), new RelogioFixo(CenarioDoParecerDaClassificacao.Instante));

    private InscricoesDaBancaNoCalculo Inscricoes() =>
        new(new(_leitor, Parecer.Pareceres), new(new(Parecer.Inscricoes), new(Substitute.For<IComprovanteDaInscricaoRepository>())));

    private DetalheDasInscricoesDaBanca Detalhes() => new(Parecer.Calculos, Parecer.Pareceres, Parecer.Motivos, Configuracoes());

    private void LerDoCalculo() => _leitor.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
        .Returns(c => [.. Parecer.Calculo.Inscricoes.Where(inscricao => c.ArgAt<Guid?>(1) is not { } pedida || inscricao.InscricaoId == pedida).Select(inscricao => new InscricaoComCausas(
            inscricao, inscricao.Sentido == SentidoDoMotivo.Desfavoravel ? SituacaoDaPessoaNoCalculo.DasPessoas(Parecer.Calculo, [inscricao.InscricaoId]).Single().Causas : NenhumaCausa))]);

    private ResumoDaInscricaoDoProcesso Resumo(Guid id, bool comNome)
    {
        int pessoa = Array.IndexOf(Parecer.Pessoas, id);
        return new(id, Numero(pessoa), SituacaoInscricao.Enviada, Guid.Empty, null, null, comNome ? Nome(pessoa) : null, null, null);
    }

    private async Task PublicarComRegrasDeEliminacaoAsync()
    {
        VersaoConfiguracao versao = await VersaoVigenteAsync();
        EnvelopeReidratado lido = Parecer.Codecs.Reidratar(versao).Value!;
        ConfiguracaoPublicada comModalidades = VersaoComTresModalidades.De(lido.Configuracao, [Parecer.Calculo.Ofertas.Single().OfertaCursoOrigemId]);
        Parecer.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(comModalidades,
            lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        Parecer.Processos.ObterVersaoDoProcessoAsync(Parecer.ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
    }

    private sealed class LeituraDireta : ILeituraNoMesmoInstante
    {
        public Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> ler, CancellationToken cancellationToken) => ler(cancellationToken);
    }
}
