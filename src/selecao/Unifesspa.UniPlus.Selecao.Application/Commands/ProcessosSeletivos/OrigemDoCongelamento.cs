namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json.Nodes;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ProcessosSeletivos.Edicao;
using Domain.ProcessosSeletivos.FasesEEtapas;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ProcessosSeletivos.Publicacao;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Kernel.Results;

using Queries.ProcessosSeletivos;

using Services;

using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// De onde a versão que nasce parte: a primeira publicação, que não tem versão anterior, ou uma retificação, que
/// parte da versão vigente. A conferência do congelamento é a mesma para as duas operações; o que muda vem daqui,
/// e a primeira publicação responde com o neutro de cada pergunta (sem retificação, sem dados já coletados, sem
/// tipo de ato já congelado, sem anexo vigente).
/// </summary>
internal abstract record OrigemDoCongelamento
{
    /// <summary>
    /// O momento da operação, como o documento do edital e o ato o citam ao serem recusados: "na publicação", "na
    /// retificação".
    /// </summary>
    public abstract string DescricaoDaOperacao { get; }

    public virtual PresencaDaRegraDoMomento? MomentoEnviado => null;

    protected static PresencaDaRegraDoMomento? PresencaDoMomento(PreenchimentoNoDocumento? preenchimento) =>
        preenchimento is null ? null : preenchimento.RegraDoMomentoDoRemanejamento is null
            ? PresencaDaRegraDoMomento.Ausente : PresencaDaRegraDoMomento.Presente;

    /// <summary>
    /// O que impede a operação pelo estado do processo, antes de qualquer leitura e de qualquer conferência da configuração:
    /// é conflito de estado, e a recusa impede o congelamento. Fica fora da ordem dos assuntos de regra da configuração.
    /// </summary>
    public abstract Result ConferirEstado(ProcessoSeletivo processo);

    /// <summary>
    /// A precondição do <c>If-Match</c> contra a versão vigente, lida depois da espera pelo bloqueio e conferida só depois do estado:
    /// o processo que não está publicado ou o motivo ausente recusam antes de a versão ser comparada. A primeira publicação não tem versão.
    /// </summary>
    public abstract Result ConferirPrecondicao();

    internal Result ConferirEstadoEPrecondicao(ProcessoSeletivo processo)
    {
        Result estado = ConferirEstado(processo);
        return estado.IsFailure ? estado : ConferirPrecondicao();
    }

    /// <summary>
    /// A origem que liga as posições canônicas das causas às posições do documento recebido: a da própria declaração na primeira
    /// publicação e, na retificação, a das fases e etapas que o documento enviado traz.
    /// </summary>
    public abstract OrigemNoDocumento OrigemDasCausas(ConfiguracaoDeclarada declaracao);

    /// <summary>
    /// A mudança que a operação aplica ao processo antes de a configuração ser conferida: nenhuma na primeira publicação, e na
    /// retificação os períodos das fases e etapas, as exigências e as regras de comprovação.
    /// </summary>
    public abstract Task<Result<OrigemDoCongelamento>> AplicarAoProcessoAsync(AplicacaoDoDocumentoDaRetificacao servico, ProcessoSeletivo processo,
        InstanteDoComando instante, CancellationToken cancellationToken);

    /// <summary>
    /// O que a operação confere sobre o que o processo já fez e o documento mudou, no instante único da operação: o corte da
    /// retificação e as regras de prazo. A primeira publicação não tem o que conferir.
    /// </summary>
    public abstract Task<CondicoesConferidas> ConferirCondicoesAsync(
        ConferenciaDasCondicoesDaRetificacao condicoes, ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken);

    /// <summary>
    /// O instante único da operação, lido depois da trava do processo: o do relógio na primeira publicação, e, na
    /// retificação, o maior entre o relógio e a vigência da versão que ela sucede.
    /// </summary>
    public abstract Result<InstanteDoComando> LerOInstante(LeituraDoInstanteDoComando instantes);

    /// <summary>O ato que a versão emenda e o motivo; nulo quando a versão não retifica nada.</summary>
    public abstract RetificacaoDoEdital? Retificacao { get; }

    /// <summary>O número da versão que nasce: o da abertura na primeira publicação, ou o que sucede a versão vigente.</summary>
    public abstract int NumeroDaVersaoQueNasce { get; }

    /// <summary>A ordem dos formulários declarada para a versão que nasce, quando disponível.</summary>
    public abstract IReadOnlyList<CodigoDoFormulario>? OrdemDosFormularios(ProcessoSeletivo processo);

    /// <summary>O que a versão vigente congelou das exigências e dos dados derivados; nulo sem versão vigente.</summary>
    public abstract CongeladoNaVersaoVigente? CongeladoNaVersaoVigente { get; }

    /// <summary>A classificação dos tipos de ato que a versão vigente já congelou, ou a falha do codec ao lê-la.</summary>
    public abstract Result<IReadOnlyDictionary<string, TipoDeAtoCongelado>> TiposJaCongelados();

    public abstract ListasVaziasJaGravadas ListasVaziasJaGravadas();

    /// <summary>As fases do cronograma da versão vigente, reidratadas do registro; nulo quando não há versão publicada.</summary>
    /// <exception cref="InvalidOperationException">A versão vigente não foi lida: a conferência já a recusou antes de chegar aqui.</exception>
    public abstract IReadOnlyCollection<FaseCronograma>? FasesDaVersaoPublicada();

    /// <summary>
    /// Os anexos da versão vigente; ao pedido sem lista (<paramref name="herdaOsDaVersao"/>), são eles que a versão
    /// nova herda.
    /// </summary>
    public abstract IReadOnlyList<AnexoDoEdital> AnexosVigentes(bool herdaOsDaVersao);

    /// <summary>
    /// Os dados que as versões publicadas já coletaram, no ponto em que a cópia refeita dos dados do item precisa deles; nulo quando não há
    /// versão publicada. A retificação os lê das versões publicadas.
    /// </summary>
    public abstract Task<Result<DadosDasVersoesPublicadas?>> DadosJaPublicadosAsync(
        LeituraDasVersoesPublicadas versoes, ProcessoSeletivo processo, CancellationToken cancellationToken);

    /// <summary>
    /// A declaração que a conferência lê do processo, e em cuja posição as causas se apontam: a do processo gravado, ou a
    /// do documento recebido, com a posição enviada de cada parte e as partes recusadas.
    /// </summary>
    public virtual ConfiguracaoDeclarada DeclaracaoConferida(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);

        return processo.Declaracao();
    }

    /// <summary>As escolhas novas a gravar junto da versão.</summary>
    public virtual IReadOnlyList<MotivoEscolhidoComOrigem> MotivosAGravar { get; init; } = [];

    /// <summary>Os motivos escolhidos para a versão que nasce: os gravados para o processo, ou os que o documento traz.</summary>
    public virtual async Task<MotivosEscolhidos> EscolhaDeMotivosAsync(
        IMotivoDeDecisaoDoProcessoRepository motivos, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(motivos);

        return new MotivosEscolhidos(
            await motivos.ListarEscolhaAtualComOrigemAsync(processoId, cancellationToken).ConfigureAwait(false), NumeroDaVersaoQueNasce);
    }
}

/// <summary>A publicação de abertura: nenhuma versão a precede.</summary>
internal record PrimeiraPublicacao : OrigemDoCongelamento
{
    public override string DescricaoDaOperacao => "na publicação";

    public override Result ConferirEstado(ProcessoSeletivo processo) =>
        TransicoesDaVersao.ConferirEstadoParaPublicar(processo.Situacao);

    public override Result ConferirPrecondicao() => Result.Success();

    public override OrigemNoDocumento OrigemDasCausas(ConfiguracaoDeclarada declaracao) => declaracao.Origem;

    public override Task<Result<OrigemDoCongelamento>> AplicarAoProcessoAsync(AplicacaoDoDocumentoDaRetificacao servico, ProcessoSeletivo processo,
        InstanteDoComando instante, CancellationToken cancellationToken) => Task.FromResult(Result<OrigemDoCongelamento>.Success(this));

    public override Task<CondicoesConferidas> ConferirCondicoesAsync(
        ConferenciaDasCondicoesDaRetificacao condicoes, ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken) =>
        Task.FromResult(CondicoesConferidas.Nenhuma);

    public override Result<InstanteDoComando> LerOInstante(LeituraDoInstanteDoComando instantes) =>
        instantes.Ler();

    public override RetificacaoDoEdital? Retificacao => null;

    public override int NumeroDaVersaoQueNasce => VersaoConfiguracao.NumeroDaAbertura;

    public override IReadOnlyList<CodigoDoFormulario>? OrdemDosFormularios(ProcessoSeletivo processo) => null;

    public override CongeladoNaVersaoVigente? CongeladoNaVersaoVigente => null;

    public override ListasVaziasJaGravadas ListasVaziasJaGravadas() => Unifesspa.UniPlus.Regras.Services.ListasVaziasJaGravadas.Todas;

    public override Result<IReadOnlyDictionary<string, TipoDeAtoCongelado>> TiposJaCongelados() =>
        Result<IReadOnlyDictionary<string, TipoDeAtoCongelado>>.Success(new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal));

    public override IReadOnlyCollection<FaseCronograma>? FasesDaVersaoPublicada() => null;

    public override IReadOnlyList<AnexoDoEdital> AnexosVigentes(bool herdaOsDaVersao) => [];

    public override Task<Result<DadosDasVersoesPublicadas?>> DadosJaPublicadosAsync(
        LeituraDasVersoesPublicadas versoes, ProcessoSeletivo processo, CancellationToken cancellationToken) =>
        Task.FromResult(Result<DadosDasVersoesPublicadas?>.Success(null));
}

/// <summary>
/// A publicação de abertura que parte do documento do rascunho: o processo existe só em memória, o instante já foi lido uma
/// vez depois da trava, e a declaração e os motivos escolhidos vêm do documento, e não do que está gravado.
/// </summary>
/// <param name="Instante">O instante único da operação.</param>
/// <param name="PosicoesNoDocumento">A posição enviada de cada parte e as partes que a leitura do documento recusou.</param>
/// <param name="Motivos">Os motivos escolhidos que o documento traz, com o motivo de origem no cadastro.</param>
internal sealed record PrimeiraPublicacaoDoRascunho(
    InstanteDoComando Instante, OrigemNoDocumento PosicoesNoDocumento, IReadOnlyList<MotivoEscolhidoComOrigem> Motivos,
    IReadOnlyList<OpcoesDoDado> OpcoesDoDocumento, PreenchimentoNoDocumento? Preenchimento = null) : PrimeiraPublicacao
{
    public override PresencaDaRegraDoMomento? MomentoEnviado => PresencaDoMomento(Preenchimento);

    public override IReadOnlyList<CodigoDoFormulario> OrdemDosFormularios(ProcessoSeletivo processo) =>
        [.. PosicoesNoDocumento.NaOrdemDeOrigem(PartesRecusadasDaColeta.ListaDosFormularios, processo.Formularios.Count).Select(i => processo.Formularios[i].Codigo)];

    public override Result<InstanteDoComando> LerOInstante(LeituraDoInstanteDoComando instantes) =>
        Result<InstanteDoComando>.Success(Instante);

    public override ConfiguracaoDeclarada DeclaracaoConferida(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);

        ConfiguracaoDeclarada declaracao = processo.Declaracao();

        return declaracao.ComOrigemDoDocumento(PosicoesNoDocumento.ComAsListasDaColeta(ListasDaColeta.Refeitas(declaracao, PosicoesNoDocumento)))
            .ComOpcoesDoDocumento(OpcoesDoDocumento);
    }

    public override Task<MotivosEscolhidos> EscolhaDeMotivosAsync(
        IMotivoDeDecisaoDoProcessoRepository motivos, Guid processoId, CancellationToken cancellationToken) =>
        Task.FromResult(new MotivosEscolhidos(Motivos, NumeroDaVersaoQueNasce));
}

/// <summary>A versão vigente sobre a qual uma retificação parte, o <c>If-Match</c> do pedido, o motivo e o que o codec leu da versão.</summary>
internal sealed record BaseDaRetificacao(
    VersaoConfiguracao VersaoVigente, PrecondicaoIfMatch Precondicao, string Motivo, Result<EnvelopeReidratado> VersaoReidratada);

/// <summary>
/// O que o documento enviado muda em relação à versão base: as diferenças que ele traz e os períodos que ele escreve. A retificação parte
/// da exportação da versão vigente: a posição de cada parte da coleta no documento enviado é a que ela tem no processo antes de o
/// congelamento refazer a coleta, e a parte que a recópia acrescenta não está nele.
/// </summary>
/// <param name="Alteracoes">As diferenças do documento em relação à versão vigente.</param>
/// <param name="Periodos">Os períodos que o documento escreve.</param>
/// <param name="PosicoesDaColeta">A posição no documento enviado de cada parte da coleta, por referência da entidade; sem ela, a coleta segue a ordem canônica.</param>
internal sealed record DocumentoDaRetificacao(
    AlteracoesDoDocumento Alteracoes, PeriodosRetificados Periodos, DeclaracoesDoDocumento Declaracoes, JsonObject Enviado, IReadOnlyDictionary<object, int>? PosicoesDaColeta = null)
{
    internal IReadOnlyList<BancaRetirada> BancasRetiradas { get; init; } = [];

    internal Guid[] IdentificadoresDasBancasRetiradas => BancasRetiradas.Select(static banca => banca.Id).ToArray();

    /// <summary>O documento de uma retificação sobre o processo como está agora, antes de o congelamento refazer a coleta.</summary>
    internal static DocumentoDaRetificacao DoProcesso(AlteracoesDoDocumento alteracoes, PeriodosRetificados periodos, ProcessoSeletivo processo, DeclaracoesDoDocumento declaracoes, JsonObject enviado)
    {
        ConfiguracaoDeclarada declaracaoDoProcesso = processo.Declaracao();
        return new(alteracoes, periodos, declaracoes, enviado, ListasDaColeta.PosicoesNaExportacao(declaracaoDoProcesso))
        {
            BancasRetiradas = BancaRetirada.Das(declaracoes, declaracaoDoProcesso.Cronograma.CronogramaFases, declaracaoDoProcesso.Avaliacao.Etapas, alteracoes)
                .Concat(BancaRetirada.DosLugaresRetirados(alteracoes, declaracaoDoProcesso)).DistinctBy(static banca => banca.Id).ToArray(),
        };
    }

    internal IReadOnlyList<CodigoDoFormulario> OrdemDosFormularios() =>
        [.. Declaracoes.Formularios.Select(static formulario => CodigoDoFormulario.Criar(formulario.Codigo).Value
            ?? throw new InvalidOperationException("O documento aprovado da retificação traz formulário sem código válido."))];
}

/// <summary>
/// A retificação pelo envio único do documento: parte da versão vigente, e os dados já coletados saem das versões publicadas.
/// O documento aplica períodos, exigências e regras de comprovação. Os ciclos novos vêm do pedido: só chega
/// à gravação quem passou na conferência deles.
/// </summary>
internal sealed record RetificacaoPeloDocumento(BaseDaRetificacao Base, DocumentoDaRetificacao Documento, CiclosNovosDeclarados CiclosNovos) : OrigemDoCongelamento
{
    /// <summary>A retificação que não declara ciclo novo.</summary>
    public RetificacaoPeloDocumento(BaseDaRetificacao baseDaRetificacao, DocumentoDaRetificacao documento)
        : this(baseDaRetificacao, documento, CiclosNovosDeclarados.Nenhum)
    {
    }

    public override string DescricaoDaOperacao => "na retificação";

    public override PresencaDaRegraDoMomento? MomentoEnviado => Documento.Alteracoes.MudaOPreenchimento
        ? PresencaDoMomento(Documento.Declaracoes.Vagas?.Preenchimento) : null;

    public override Result ConferirPrecondicao() =>
        TransicoesDaVersao.ConferirPrecondicaoDaRetificacao(Base.Precondicao, Base.VersaoVigente);

    public override OrigemNoDocumento OrigemDasCausas(ConfiguracaoDeclarada declaracao)
    {
        OrigemNoDocumento dosPeriodos = OrigemDaLeitura.TemLista(CronogramaDoProcesso.ListaDasFases) ? OrigemDaLeitura : OrigemNoDocumento.Reunir(
            [Documento.Periodos.OrigemDasPosicoes(declaracao), OrigemDaLeitura]);
        if (Documento.PosicoesDaColeta is null) return dosPeriodos;

        Dictionary<object, int> posicoes = new(Documento.PosicoesDaColeta, ReferenceEqualityComparer.Instance);
        foreach ((object parte, int posicao) in OrigemDaLeitura.PosicoesDasPartes) posicoes[parte] = posicao;
        OrigemNoDocumento daColeta = OrigemNoDocumento.DasPartes(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal), posicoes);

        return OrigemNoDocumento.Reunir(
            [dosPeriodos, OrigemNoDocumento.DasPosicoes(ListasDaColeta.Refeitas(declaracao, daColeta))]);
    }

    private OrigemNoDocumento OrigemDaLeitura { get; init; } = OrigemNoDocumento.Identidade;

    public override IReadOnlyList<MotivoEscolhidoComOrigem> MotivosAGravar { get; init; } = [];

    internal IReadOnlyList<MotivoComLugar> MotivosQueSaem { get; init; } = [];

    public override async Task<MotivosEscolhidos> EscolhaDeMotivosAsync(
        IMotivoDeDecisaoDoProcessoRepository motivos, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(motivos);
        IReadOnlyList<MotivoEscolhidoComOrigem> anteriores = await motivos.ListarEscolhaAtualComOrigemAsync(processoId, cancellationToken).ConfigureAwait(false);
        return new MotivosEscolhidos([.. anteriores.Where(m => !MotivosQueSaem.Any(s => s.Corresponde(m.Escolhido))), .. MotivosAGravar], NumeroDaVersaoQueNasce);
    }

    public override async Task<Result<OrigemDoCongelamento>> AplicarAoProcessoAsync(AplicacaoDoDocumentoDaRetificacao servico, ProcessoSeletivo processo,
        InstanteDoComando instante, CancellationToken cancellationToken)
    {
        Result<DocumentoAplicado> aplicada = await servico.AplicarAsync(Documento, Base.VersaoVigente, processo, instante, cancellationToken, Base.VersaoReidratada.IsSuccess ? Base.VersaoReidratada.Value!.Configuracao : null).ConfigureAwait(false);
        return aplicada.IsFailure
            ? Result<OrigemDoCongelamento>.ValidationFailure(aplicada.Errors)
            : Result<OrigemDoCongelamento>.Success(this with { OrigemDaLeitura = aplicada.Value!.Origem, MotivosAGravar = aplicada.Value.MotivosNovos, MotivosQueSaem = aplicada.Value.MotivosQueSaem, Documento = Documento with { Alteracoes = aplicada.Value.Alteracoes } });
    }

    public override ConfiguracaoDeclarada DeclaracaoConferida(ProcessoSeletivo processo) =>
        processo.Declaracao().ComOrigemDoDocumento(OrigemDaLeitura);

    public override Task<CondicoesConferidas> ConferirCondicoesAsync(
        ConferenciaDasCondicoesDaRetificacao condicoes, ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken) =>
        condicoes.ConferirAsync(processo, this, instante, cancellationToken);

    public override Result ConferirEstado(ProcessoSeletivo processo) =>
        TransicoesDaVersao.ConferirEstadoParaRetificar(processo.Id, processo.Situacao, Base.VersaoVigente, Base.Motivo);

    public override Result<InstanteDoComando> LerOInstante(LeituraDoInstanteDoComando instantes) =>
        instantes.LerNaSucessaoDe(Base.VersaoVigente);

    public override RetificacaoDoEdital? Retificacao => new(Base.VersaoVigente.AtoCriadorId, Base.Motivo, CiclosNovosNaVersaoBase());

    // As identidades dos itens na versão base, ordenadas pela chave, como o documento congelado as grava.
    private IReadOnlyList<IdentidadeDoItemDoEdital> CiclosNovosNaVersaoBase()
    {
        if (CiclosNovos.Itens.Count == 0)
        {
            return [];
        }

        ConfiguracaoPublicada daBase = Base.VersaoReidratada.Value!.Configuracao;

        return [.. CiclosNovos.ItensNaVersao(daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas).OrderBy(static item => item.Chave, StringComparer.Ordinal)];
    }

    public override int NumeroDaVersaoQueNasce => VersaoConfiguracao.NumeroDaSucessora(Base.VersaoVigente.NumeroVersao);

    public override IReadOnlyList<CodigoDoFormulario> OrdemDosFormularios(ProcessoSeletivo processo) => Documento.OrdemDosFormularios();

    public override CongeladoNaVersaoVigente? CongeladoNaVersaoVigente =>
        ProtecaoVigenteDasExigenciasDoProcesso.DoEnvelope(Base.VersaoReidratada);

    public override ListasVaziasJaGravadas ListasVaziasJaGravadas() => Base.VersaoReidratada.IsSuccess
        ? ListasVaziasDaVersaoPublicada.De(Base.VersaoReidratada.Value!.Configuracao)
        : Unifesspa.UniPlus.Regras.Services.ListasVaziasJaGravadas.Nenhuma;

    public override Result<IReadOnlyDictionary<string, TipoDeAtoCongelado>> TiposJaCongelados() =>
        CongelamentoDosTiposDeAto.DoEnvelope(Base.VersaoReidratada);

    public override IReadOnlyCollection<FaseCronograma>? FasesDaVersaoPublicada() =>
        Base.VersaoReidratada.IsSuccess
            ? Base.VersaoReidratada.Value!.Configuracao.Cronograma.CronogramaFases
            : throw new InvalidOperationException("A versão vigente não foi lida, e a conferência da precedência não tem com o que comparar o cronograma.");

    public override IReadOnlyList<AnexoDoEdital> AnexosVigentes(bool herdaOsDaVersao) =>
        LeituraDoCertameEdital.AnexosDaVersao(Base.VersaoVigente, herdaOsDaVersao);

    public override Task<Result<DadosDasVersoesPublicadas?>> DadosJaPublicadosAsync(
        LeituraDasVersoesPublicadas versoes, ProcessoSeletivo processo, CancellationToken cancellationToken) =>
        versoes.LerAsync(processo.Id, cancellationToken);
}
