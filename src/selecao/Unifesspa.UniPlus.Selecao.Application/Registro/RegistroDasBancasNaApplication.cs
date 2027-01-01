namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Microsoft.Extensions.DependencyInjection;

using Services;
using Services.AcessoPelaBanca;
using Services.AnaliseDosCadastros;
using Services.AtribuicaoDosCadastros;
using Services.CadastroDasBancas;
using Services.CadastrosDaBanca;
using Services.ComposicaoDasBancas;
using Services.Convocacoes;
using Services.ConvocadosDaBiopsicossocial;
using Services.EncaminhamentoAsBancas;
using Services.IndicacaoDaBanca;
using Services.MarcacoesDaConferencia;
using Services.PreAnalise;
using Services.Recursos;
using Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Registra os serviços das bancas da Seleção: o cadastro pela unidade, a composição, o encaminhamento, a indicação pela unidade, a
/// distribuição dos cadastros, o parecer, a devolução, a votação, a consulta dos cadastros e a agenda das sessões.
/// </summary>
internal static class RegistroDasBancasNaApplication
{
    internal static void AddBancasDaSelecao(this IServiceCollection services)
    {
        AddComposicaoDasBancas(services);
        AddCadastroDasBancas(services);
        AddPortarias(services);
        AddEncaminhamentoAsBancas(services);
        AddIndicacaoDaBanca(services);
        AddConvocadosDaBiopsicossocial(services);
        AddAtribuicaoDosCadastros(services);
        AddVotacaoDasBancas(services);
        services.AddAgendaDasBancas();
        AddConsultaDosCadastros(services);
        AddPreAnalise(services);
    }

    private static void AddPortarias(IServiceCollection services)
    {
        services.AddScoped<Services.Portarias.AcessoAsPortarias>();
        services.AddScoped<Services.Portarias.EscolhaNaPortaria>();
        services.AddScoped<Services.ContasPorCpf.BuscaDeContaRegistrada>();
        services.AddScoped<Services.Portarias.AcessoDaConsultaPorPortaria>();
        services.AddScoped<Services.Portarias.TermoAproveitavel>();
        services.AddScoped<Services.Portarias.BuscaDaPessoaAIncluir>();
        services.AddScoped<Services.Portarias.GravacaoDoContatoDaPessoa>();
        services.AddScoped<Services.Portarias.ConferenciaDaInclusao>();
        services.AddScoped<Services.Portarias.GravacaoDaInclusao>();
        services.AddScoped<Services.Portarias.BancasDasPessoasDaPortaria>();
        services.AddScoped<Services.Portarias.RetiradaDaPessoa>();
        services.AddScoped<Services.Portarias.DetalheDaPortaria>();
    }

    private static void AddCadastroDasBancas(IServiceCollection services)
    {
        services.AddScoped<AcessoAoCadastroDasBancas>();
        services.AddScoped<CadastroDaBancaSobTrava>();
        services.AddScoped<ConferenciaDasPendenciasDaBanca>();
        services.AddScoped<LeituraDoCadastroDasBancas>();
    }

    private static void AddEncaminhamentoAsBancas(IServiceCollection services)
    {
        services.AddScoped<PassagemDoConvocadoPelosLugares>();
        services.AddScoped<AnalisesDevidasDaConvocacao>();
        services.AddScoped<BancasProntasParaReceberConvocados>();
        services.AddScoped<SituacaoAtualDasBancas>();
        services.AddScoped<IAnalisesSemBancaDosConvocados, AnalisesSemBancaDosConvocados>();
        services.AddScoped<GravacaoDoEncaminhamento>();
        services.AddScoped<EscolhaDoDestinoDaConvocacao>();
        services.AddScoped<EncaminhamentoDaConvocacaoAsBancas>();
        services.AddScoped<LeituraDaEsperaPorEntrevista>();
        services.AddScoped<LeituraDaMarcacaoDasEntrevistas>();
        services.AddScoped<MarcacaoDasEntrevistasDaAnalise>();
    }

    private static void AddIndicacaoDaBanca(IServiceCollection services)
    {
        services.AddScoped<LeituraDasAnalisesDaChamada>();
        services.AddScoped<LeituraDaAnaliseNasChamadas>();
        services.AddScoped<AnalisesQueCabemAUnidade>();
        services.AddScoped<LeituraDosConvocadosNaIndicacao>();
        services.AddScoped<ApuracaoDasConvocacoesDaAnalise>();
        services.AddScoped<DadosDasPessoasNaAnalise>();
        services.AddScoped<MotivosDasEntrevistas>();
        services.AddScoped<ConsultaDasConvocacoesDaAnalise>();
        services.AddScoped<ConferenciaDaIndicacao>();
        services.AddScoped<IndicacaoDaBancaPelaUnidade>();
    }

    private static void AddConvocadosDaBiopsicossocial(IServiceCollection services)
    {
        services.AddScoped<ChamadasDaBiopsicossocial>();
        services.AddScoped<AcessoAosConvocadosDaBiopsicossocial>();
        services.AddScoped<ApuracaoDosConvocadosDaBiopsicossocial>();
        services.AddScoped<ConsultaDosConvocadosDaBiopsicossocial>();
        services.AddScoped<ResumoDosConvocadosDaBiopsicossocial>();
    }

    private static void AddAtribuicaoDosCadastros(IServiceCollection services)
    {
        services.AddScoped<ResolvedorDoAtoDaBancaDaEtapa>();
        services.AddScoped<TravasDoCadastro>();
        services.AddScoped<ConferenciaDoMomentoDeAssumir>();
        services.AddScoped<DesignacaoDeQuemAvaliaSobTrava>();
        services.AddScoped<ConferenciaDaAssuncao>();
        services.AddScoped<AssuncaoDoCadastro>();
        services.AddScoped<PreparoDaAtribuicao>();
        services.AddScoped<ConferenciaDoDestino>();
        services.AddScoped<ConferenciaDosCadastros>();
        services.AddScoped<ConferenciaDaAtribuicao>();
        services.AddScoped<AtribuicaoAPessoaEscolhida>();
        AddAnaliseDosCadastros(services);
        AddParecerDaBanca(services);
        AddDevolucaoDoCadastro(services);
    }

    private static void AddVotacaoDasBancas(IServiceCollection services)
    {
        services.AddScoped<LeituraDaAvaliacaoEmVotacao>();
        services.AddScoped<LeituraDosDocumentosEmVotacao>();
        services.AddScoped<SituacaoDoCadastroNaVotacao>();
        services.AddScoped<TravaDaAvaliacaoEmVotacao>();
        services.AddScoped<GravacaoDaVotacao>();
        services.AddScoped<ConsultaDaVotacao>();
        services.AddScoped<VotacaoNaListaDeCadastros>();
        AddAtosDaVotacao(services);
    }

    private static void AddAtosDaVotacao(IServiceCollection services)
    {
        services.AddScoped<PreparoDoVoto>();
        services.AddScoped<RegistroDoVoto>();
        services.AddScoped<EncerramentoDaAvaliacaoEmVotacao>();
        services.AddScoped<PreparoDoParecerDaVotacao>();
        services.AddScoped<ConclusaoPelaVotacao>();
        services.AddScoped<RegistroDoParecerDaVotacao>();
    }

    private static void AddAnaliseDosCadastros(IServiceCollection services)
    {
        services.AddScoped<ResultadoPublicadoDaChamada>();
        services.AddScoped<LeituraDaSituacaoDaBanca>();
        services.AddScoped<BuscaDoCadastroSobTrava>();
        services.AddScoped<ConferenciaDaInscricaoDoCadastro>();
        services.AddScoped<EnviosDaInscricao>();
    }

    private static void AddParecerDaBanca(IServiceCollection services)
    {
        services.AddScoped<InicioDaAnaliseDaConvocacao>();
        services.AddScoped<PreparoDoParecer>();
        services.AddScoped<ConferenciaDoEstadoParaOParecer>();
        services.AddScoped<GravacaoDoParecer>();
        services.AddScoped<ConclusaoDoParecer>();
        services.AddScoped<LeituraDoCadastroAntesDasTravas>();
        services.AddScoped<PreparoDasMarcacoes>();
        services.AddScoped<ConferenciaDoEstadoDoCadastro>();
        services.AddScoped<GravacaoDasMarcacoes>();
    }

    private static void AddDevolucaoDaPreAnalise(IServiceCollection services)
    {
        services.AddScoped<PreAnalisesDoConvocado>();
        services.AddScoped<PreparoDaDevolucaoDaPreAnalise>();
        services.AddScoped<ConferenciaDaDevolucaoDaPreAnalise>();
        services.AddScoped<DevolucaoDaPreAnalise>();
        services.AddScoped<FormulariosDaPreAnaliseParaDevolver>();
        services.AddScoped<ConsultaDasPreAnalisesDoConvocado>();
    }

    private static void AddDevolucaoDoCadastro(IServiceCollection services)
    {
        services.AddScoped<LeituraDoCadastroDeQuemConduz>();
        services.AddScoped<LeituraDoCadastroParaADevolucao>();
        services.AddScoped<PreparoDaDevolucao>();
        services.AddScoped<ConferenciaDaDevolucao>();
        services.AddScoped<GravacaoDaDevolucao>();
        services.AddScoped<DevolucaoDoCadastro>();
    }

    private static void AddConsultaDosCadastros(IServiceCollection services)
    {
        services.AddScoped<QuemLeOsCadastros>();
        services.AddScoped<BancasEmQueAPessoaAvalia>();
        services.AddScoped<ProjecaoDosCadastros>();
        services.AddScoped<ReservaDosCadastros>();
        services.AddScoped<ListagemDosCadastros>();
        services.AddScoped<BuscaNosCadastros>();
        services.AddScoped<ResumoDosCadastros>();
        AddAberturaDoCadastro(services);
    }

    private static void AddAberturaDoCadastro(IServiceCollection services)
    {
        services.AddScoped<AcessoAoConteudoDoCadastro>();
        services.AddScoped<LeituraDosCadastros>();
        services.AddScoped<ApuracaoDosCadastros>();
        services.AddScoped<DocumentosDoCadastro>();
        services.AddScoped<ItensDoCadastroAberto>();
        services.AddScoped<ItensDeConferenciaDoCadastro>();
        services.AddScoped<ConteudoLidoPelaBanca>();
        services.AddScoped<AcessoAoCadastro>();
        services.AddScoped<AberturaDoCadastro>();
        services.AddScoped<LeituraDaAnaliseDoCadastro>();
        services.AddScoped<AberturaDoArquivoDoCadastro>();
        services.AddScoped<RevelacaoDoCpfDoCadastro>();
        AddImpedimentosDoCadastro(services);
    }

    private static void AddImpedimentosDoCadastro(IServiceCollection services)
    {
        services.AddScoped<ImpedimentosDoParecer>();
        services.AddScoped<ImpedimentosDaDevolucao>();
        services.AddScoped<ImpedimentosDoCadastro>();
    }

    private static void AddPreAnalise(IServiceCollection services)
    {
        services.AddScoped<FormulariosDaBancaNaConvocacao>();
        services.AddScoped<ContextoDosPedidosDoCadastro>();
        services.AddScoped<PreparoDaConclusaoDaPreAnalise>();
        services.AddScoped<GravacaoDaConclusaoDaPreAnalise>();
        services.AddScoped<ConclusaoDaPreAnaliseDoCadastro>();
        services.AddScoped<RascunhoDaPreAnaliseConcluida>();
        services.AddScoped<PreparoDaReaberturaDaPreAnalise>();
        services.AddScoped<GravacaoDaReaberturaDaPreAnalise>();
        services.AddScoped<ReaberturaDaPreAnaliseDoCadastro>();
        AddDevolucaoDaPreAnalise(services);
        AddLeiturasDaPreAnalise(services);
        AddAvisoDaPreAnalise(services);
    }

    private static void AddAvisoDaPreAnalise(IServiceCollection services)
    {
        services.AddScoped<CadastrosPendentesDaPreAnalise>();
        services.AddScoped<PreAnalisesSemConclusao>();
        services.AddScoped<QuemAvisarDaPreAnalise>();
        services.AddScoped<AvisosDaPreAnaliseDaBanca>();
        services.AddScoped<AvisoDePreAnaliseSemConclusao>();
        services.AddOptions<AvisoDePreAnaliseSemConclusaoOptions>();
    }

    private static void AddLeiturasDaPreAnalise(IServiceCollection services)
    {
        services.AddScoped<LeituraDasMarcacoesSalvas>();
        services.AddScoped<LeituraDaPreAnalise>();
        services.AddScoped<PedidosEntreguesDaConvocacao>();
        services.AddScoped<MontagemDosPedidosDaPessoa>();
        services.AddScoped<SituacoesDosItensPedidos>();
    }

    private static void AddComposicaoDasBancas(IServiceCollection services)
    {
        services.AddScoped<AtuacoesDaSubstitutaNasBancas>();
        services.AddScoped<LeituraDaDesignacao>();
        services.AddScoped<BloqueioDasBancasParalelas>();
        services.AddScoped<ComposicaoDaBancaSobTrava>();
        services.AddScoped<AutoriaDoAto>();
        services.AddScoped<SubstituicaoComSuplenteDaPortaria>();
        services.AddScoped<SubstituicaoComDesignacaoExistente>();
        services.AddScoped<ImpedimentoDaSubstituta>();
        services.AddScoped<LugarDaBancaNaVersao>();
        services.AddScoped<AnalisesNaVersaoVigente>();
        services.AddScoped<AcessoAsAnalisesDaFase>();
    }
}
