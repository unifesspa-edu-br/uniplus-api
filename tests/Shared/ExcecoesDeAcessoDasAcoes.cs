namespace Unifesspa.UniPlus.TestSupport;

using Unifesspa.UniPlus.Autorizacao.API.Controllers;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Perfis;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Reclassificacoes;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Revisoes;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.RevisoesDasConcessoes;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Perfis;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Reclassificacoes;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Revisoes;
using Unifesspa.UniPlus.Configuracao.API.Controllers;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.Commands.ListaDeConferenciaDaAnalise;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.CampoDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.Queries.InscricoesDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

internal static class ExcecoesDeAcessoDasAcoes
{
    /// <summary>
    /// Actions que decidem no handler, e não em atributo, porque a decisão depende de algo que só o handler carrega. A
    /// decisão continua no ponto único, e o teste confere que o handler da mensagem recebe <see cref="IVerificadorDeAcesso"/>,
    /// direto ou pelo serviço de aplicação que o recebe no construtor.
    /// </summary>
    internal static readonly Dictionary<string, Type> DecididasNoHandler = new(StringComparer.Ordinal)
    {
        // Cada total só é consultado quando o handler confirma acesso à fila correspondente.
        [Acao(typeof(FilasDeAcessoController), nameof(FilasDeAcessoController.ObterTotais))] = typeof(ObterTotaisDasFilasDeAcessoQuery),
        // A criação do processo depende da unidade informada no corpo, porque o processo ainda não existe.
        [Acao(typeof(ProcessoSeletivoController), nameof(ProcessoSeletivoController.Criar))] = typeof(CriarProcessoSeletivoCommand),
        // A criação do rascunho depende da unidade que o documento informa, porque o rascunho ainda não existe.
        [Acao(typeof(RascunhosDeProcessosSeletivosController), nameof(RascunhosDeProcessosSeletivosController.Criar))] = typeof(CriarRascunhoDeProcessoSeletivoCommand),
        // A listagem não tem um rascunho sobre o qual decidir: o handler resolve as unidades em que a pessoa configura.
        [Acao(typeof(RascunhosDeProcessosSeletivosConsultaController), nameof(RascunhosDeProcessosSeletivosConsultaController.Listar))] = typeof(ListarRascunhosDeProcessosSeletivosQuery),
        // O detalhe, a revelação de um campo e o acesso ao arquivo dependem da inscrição (e, no campo, da classificação congelada do dado
        // e, no arquivo, da da exigência), e a recusa responde o mesmo 404 do que não existe.
        [Acao(typeof(InscricoesDoProcessoController), nameof(InscricoesDoProcessoController.Obter))] = typeof(ObterInscricaoAdministrativaQuery),
        [Acao(typeof(InscricoesDoProcessoController), nameof(InscricoesDoProcessoController.RevelarCampo))] = typeof(RevelarCampoDaInscricaoQuery),
        [Acao(typeof(InscricoesDoProcessoController), nameof(InscricoesDoProcessoController.AcessoAoDocumento))] = typeof(ObterAcessoAoDocumentoDaInscricaoQuery),
        // A emissão do comprovante decide no handler, que confere o vínculo antes das duas permissões: consultar responde o 404 do que
        // não existe, e emitir responde 403 a quem já alcança a inscrição.
        [Acao(typeof(InscricoesDoProcessoController), nameof(InscricoesDoProcessoController.EmitirComprovante))] = typeof(EmitirComprovanteDaInscricaoQuery),
        // A consulta e a alteração conferem a unidade da fase antes de carregar a composição, e a recusa responde o mesmo 404 do que não existe.
        // A consulta de conta só abre o corpo da requisição depois de o handler confirmar a permissão na unidade da banca;
        // por isso a decisão fica no handler, e a recusa responde o mesmo 404 de banca que não existe.
        // A consulta de conta da portaria lê o corpo só depois de o handler confirmar a permissão numa análise da portaria.
        [Acao(typeof(ConsultaDeContaDaPortariaController), nameof(ConsultaDeContaDaPortariaController.Consultar))] = typeof(ConsultarContaParaPortariaQuery),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.ObterNaFase))] = typeof(ObterComposicaoDaBancaQuery),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.ObterNaEtapa))] = typeof(ObterComposicaoDaBancaQuery),
        [Acao(typeof(FormasDeEncaminhamentoController), nameof(FormasDeEncaminhamentoController.Listar))] = typeof(ListarAnalisesComBancasQuery),
        [Acao(typeof(AnalisesComBancasDoProcessoController), nameof(AnalisesComBancasDoProcessoController.Listar))] = typeof(ListarAnalisesComBancasDoProcessoQuery),
        [Acao(typeof(FormasDeEncaminhamentoController), nameof(FormasDeEncaminhamentoController.ObterNaFase))] = typeof(ObterFormaDeEncaminhamentoQuery),
        [Acao(typeof(FormasDeEncaminhamentoController), nameof(FormasDeEncaminhamentoController.ObterNaEtapa))] = typeof(ObterFormaDeEncaminhamentoQuery),
        [Acao(typeof(FormasDeEncaminhamentoController), nameof(FormasDeEncaminhamentoController.DefinirNaFase))] = typeof(DefinirFormaDeEncaminhamentoCommand),
        [Acao(typeof(FormasDeEncaminhamentoController), nameof(FormasDeEncaminhamentoController.DefinirNaEtapa))] = typeof(DefinirFormaDeEncaminhamentoCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.CadastrarNaFase))] = typeof(CadastrarBancaCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.CadastrarNaEtapa))] = typeof(CadastrarBancaCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.AlterarNaFase))] = typeof(AlterarCadastroDaBancaCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.AlterarNaEtapa))] = typeof(AlterarCadastroDaBancaCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.DefinirParametrosNaFase))] = typeof(DefinirParametrosDaEntrevistaCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.DefinirParametrosNaEtapa))] = typeof(DefinirParametrosDaEntrevistaCommand),
        [Acao(typeof(ListaDeConferenciaDaAnaliseController), nameof(ListaDeConferenciaDaAnaliseController.EscolherNaFase))] = typeof(EscolherListaDeConferenciaCommand),
        [Acao(typeof(ListaDeConferenciaDaAnaliseController), nameof(ListaDeConferenciaDaAnaliseController.EscolherNaEtapa))] = typeof(EscolherListaDeConferenciaCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.EncerrarNaFase))] = typeof(EncerrarBancaCommand),
        [Acao(typeof(CadastroDasBancasController), nameof(CadastroDasBancasController.EncerrarNaEtapa))] = typeof(EncerrarBancaCommand),
        [Acao(typeof(SubstituicoesDaBancaController), nameof(SubstituicoesDaBancaController.RegistrarNaFase))] = typeof(RegistrarSubstituicaoNaBancaCommand),
        [Acao(typeof(SubstituicoesDaBancaController), nameof(SubstituicoesDaBancaController.RegistrarNaEtapa))] = typeof(RegistrarSubstituicaoNaBancaCommand),
        [Acao(typeof(SubstituicoesDaBancaController), nameof(SubstituicoesDaBancaController.AnteciparNaFase))] = typeof(AnteciparFimDaSubstituicaoCommand),
        [Acao(typeof(SubstituicoesDaBancaController), nameof(SubstituicoesDaBancaController.AnteciparNaEtapa))] = typeof(AnteciparFimDaSubstituicaoCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.IncluirNaFase))] = typeof(IncluirIntegranteNaComposicaoCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.IncluirNaEtapa))] = typeof(IncluirIntegranteNaComposicaoCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.RetirarNaFase))] = typeof(RetirarIntegranteDaComposicaoCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.RetirarNaEtapa))] = typeof(RetirarIntegranteDaComposicaoCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.ConfirmarNaFase))] = typeof(ConfirmarComposicaoDaBancaCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.ConfirmarNaEtapa))] = typeof(ConfirmarComposicaoDaBancaCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.RevogarNaFase))] = typeof(RevogarDesignacaoNaBancaCommand),
        [Acao(typeof(DesignacoesDaBancaController), nameof(DesignacoesDaBancaController.RevogarNaEtapa))] = typeof(RevogarDesignacaoNaBancaCommand),
        // A autorização dos indicadores depende do estado e da unidade do processo carregado no handler.
        [Acao(typeof(IndicadoresDoProcessoController), nameof(IndicadoresDoProcessoController.Obter))] = typeof(ObterIndicadoresDoProcessoQuery),
        [Acao(typeof(DistribuicoesDoProcessoController), nameof(DistribuicoesDoProcessoController.Obter))] = typeof(ObterDistribuicoesDoProcessoQuery),
        // A leitura das publicações previstas e dos atos aceita quem acompanha o processo na unidade dona ou quem publica na unidade de uma
        // fase, e o que se entrega depende das fases que a pessoa alcança na versão vigente.
        [Acao(typeof(ProdutosPrevistosDoProcessoController), nameof(ProdutosPrevistosDoProcessoController.Listar))] = typeof(ListarProdutosPrevistosDoProcessoQuery),
        [Acao(typeof(ProdutosPrevistosDoProcessoController), nameof(ProdutosPrevistosDoProcessoController.ObterDaBanca))] = typeof(ObterPublicacaoDaOcorrenciaQuery),
        [Acao(typeof(ProdutosPrevistosDoProcessoController), nameof(ProdutosPrevistosDoProcessoController.ObterConsolidada))] = typeof(ObterPublicacaoDaOcorrenciaQuery),
        [Acao(typeof(AtosDoProcessoController), nameof(AtosDoProcessoController.Listar))] = typeof(ListarAtosDoProcessoQuery),
        [Acao(typeof(AtosDoProcessoController), nameof(AtosDoProcessoController.Obter))] = typeof(ObterAtoDoProcessoQuery),
        // A consulta de capacidades pergunta uma permissão por ato em cada banca do processo, o que só o handler conhece pela versão
        // vigente; quem não pode recebe tudo falso, e a pergunta não registra acesso.
        [Acao(typeof(CapacidadesNaBancaController), nameof(CapacidadesNaBancaController.Obter))] = typeof(ObterCapacidadesNaBancaQuery),
        // O pedido de concessão: a etapa que se decide vem da situação do pedido, a fila pedida vem da query, e quem
        // não é parte nem decide o pedido recebe o mesmo 404 do que não existe.
        [Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Listar))] = typeof(ListarPedidosDeConcessaoQuery),
        [Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.PerfisParaPedir))] = typeof(ListarPerfisParaPedirQuery),
        [Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Obter))] = typeof(ObterPedidoDeConcessaoQuery),
        [Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Trilha))] = typeof(ObterTrilhaDoPedidoQuery),
        [Acao(typeof(AnexosDoPedidoController), nameof(AnexosDoPedidoController.LerAnexo))] = typeof(LerAnexoDoPedidoCommand),
        [Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Aprovar))] = typeof(AprovarPedidoDeConcessaoCommand),
        [Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Recusar))] = typeof(RecusarPedidoDeConcessaoCommand),
        // A governança das versões do perfil: a permissão que vale é a da etapa pedida, o cancelamento é de quem criou a
        // versão ou de quem mantém perfis, e a leitura do documento é de quem mantém perfis ou aprova pela proteção de dados.
        [Acao(typeof(AprovacaoDeVersoesController), nameof(AprovacaoDeVersoesController.Aprovar))] = typeof(AprovarVersaoDoPerfilCommand),
        [Acao(typeof(AprovacaoDeVersoesController), nameof(AprovacaoDeVersoesController.Recusar))] = typeof(RecusarVersaoDoPerfilCommand),
        [Acao(typeof(AprovacaoDeVersoesController), nameof(AprovacaoDeVersoesController.Cancelar))] = typeof(CancelarVersaoDoPerfilCommand),
        [Acao(typeof(AprovacaoDeVersoesController), nameof(AprovacaoDeVersoesController.Fila))] = typeof(ListarFilaDeVersoesQuery),
        [Acao(typeof(VersoesDoPerfilController), nameof(VersoesDoPerfilController.Ler))] = typeof(LerDocumentoDaVersaoCommand),
        // A leitura do perfil e da listagem é de quem mantém perfis ou aprova por qualquer das duas etapas; as ações de
        // manutenção seguem no atributo.
        [Acao(typeof(PerfisController), nameof(PerfisController.Listar))] = typeof(ListarPerfisQuery),
        [Acao(typeof(PerfisController), nameof(PerfisController.ObterPorId))] = typeof(ObterPerfilQuery),
        // Na revisão das concessões, o envio de decisões, a retida e o encerramento são da gestão de acessos. A proteção
        // de dados decide sua etapa; a leitura é de quem mantém perfis ou aprova por qualquer das duas etapas.
        [Acao(typeof(RevisaoDasConcessoesController), nameof(RevisaoDasConcessoesController.Obter))] = typeof(ObterRevisaoDasConcessoesDoPerfilQuery),
        [Acao(typeof(RevisaoDasConcessoesController), nameof(RevisaoDasConcessoesController.Fila))] = typeof(ListarFilaDeRevisoesDasConcessoesQuery),
        [Acao(typeof(RevisaoDasConcessoesController), nameof(RevisaoDasConcessoesController.EnviarDecisoesDaGestao))] = typeof(EnviarDecisoesDaRevisaoCommand),
        [Acao(typeof(RevisaoDasConcessoesController), nameof(RevisaoDasConcessoesController.DecidirRetida))] = typeof(DecidirRetidaDaRevisaoCommand),
        [Acao(typeof(RevisaoDasConcessoesController), nameof(RevisaoDasConcessoesController.DecidirProtecaoDeDados))] = typeof(DecidirEtapaDaProtecaoDaRevisaoCommand),
        [Acao(typeof(RevisaoDasConcessoesController), nameof(RevisaoDasConcessoesController.Encerrar))] = typeof(EncerrarRevisaoDoPerfilCommand),
        // A contenção do perfil: suspender e retomar pedem manter perfis ou a proteção de dados, e a etapa da retomada
        // define qual vale; a leitura da trilha é de quem tem uma das duas.
        [Acao(typeof(ContencaoDoPerfilController), nameof(ContencaoDoPerfilController.Suspender))] = typeof(SuspenderPerfilCommand),
        [Acao(typeof(ContencaoDoPerfilController), nameof(ContencaoDoPerfilController.Retomar))] = typeof(RetomarSuspensaoDoPerfilCommand),
        [Acao(typeof(ContencaoDoPerfilController), nameof(ContencaoDoPerfilController.ObterTrilha))] = typeof(ObterContencaoDoPerfilQuery),
        // A reclassificação do catálogo: a etapa pedida define a permissão da fila e da decisão, a leitura é de quem mantém
        // perfis ou aprova pela proteção de dados, e a divergência da governança é de quem tem uma das duas.
        [Acao(typeof(ReclassificacoesController), nameof(ReclassificacoesController.Listar))] = typeof(ListarReclassificacoesQuery),
        [Acao(typeof(ReclassificacoesController), nameof(ReclassificacoesController.Obter))] = typeof(ObterReclassificacaoQuery),
        [Acao(typeof(ReclassificacoesController), nameof(ReclassificacoesController.Decidir))] = typeof(DecidirReclassificacaoCommand),
        [Acao(typeof(ReclassificacoesController), nameof(ReclassificacoesController.Divergencias))] = typeof(ListarDivergenciasDaGovernancaQuery),
        // A revisão dos acessos: a permissão que vale depende da governança que decide o item, e a leitura é de quem
        // conduz a revisão ou de quem revê os acessos da proteção de dados.
        [Acao(typeof(RevisoesDeAcessosController), nameof(RevisoesDeAcessosController.Abrir))] = typeof(AbrirRevisaoDeAcessosCommand),
        [Acao(typeof(RevisoesDeAcessosController), nameof(RevisoesDeAcessosController.Listar))] = typeof(ListarRevisoesQuery),
        [Acao(typeof(RevisoesDeAcessosController), nameof(RevisoesDeAcessosController.Obter))] = typeof(ObterRevisaoQuery),
        [Acao(typeof(RevisoesDeAcessosController), nameof(RevisoesDeAcessosController.Confirmar))] = typeof(ConfirmarItemDaRevisaoCommand),
        [Acao(typeof(RevisoesDeAcessosController), nameof(RevisoesDeAcessosController.Revogar))] = typeof(RevogarItemDaRevisaoCommand),
        // A solicitação e a consulta da proteção do catálogo alcançam os dois cadastros de uma vez, e a permissão de cada um
        // é decidida no handler, que fica com o único DbContext da Configuração.
        [Acao(typeof(ProtecaoDoCatalogoController), nameof(ProtecaoDoCatalogoController.Solicitar))] = typeof(SolicitarAprovacaoDaProtecaoCommand),
        [Acao(typeof(ProtecaoDoCatalogoController), nameof(ProtecaoDoCatalogoController.Listar))] = typeof(ListarProtecaoDoCatalogoQuery),
        // As portarias valem para análises de uma ou mais unidades: o handler decide em cada análise que a portaria alcança.
        [Acao(typeof(PortariasController), nameof(PortariasController.Listar))] = typeof(ListarPortariasQuery),
        [Acao(typeof(PortariasController), nameof(PortariasController.Obter))] = typeof(ObterPortariaQuery),
        [Acao(typeof(PortariasController), nameof(PortariasController.Cadastrar))] = typeof(CadastrarPortariaCommand),
        [Acao(typeof(PortariasController), nameof(PortariasController.Alterar))] = typeof(AlterarPortariaCommand),
        [Acao(typeof(PortariasController), nameof(PortariasController.IniciarEnvioDoTermo))] = typeof(IniciarEnvioDoTermoCommand),
        [Acao(typeof(PessoasDaPortariaController), nameof(PessoasDaPortariaController.Incluir))] = typeof(IncluirPessoaNaPortariaCommand),
        [Acao(typeof(PessoasDaPortariaController), nameof(PessoasDaPortariaController.TrocarTermo))] = typeof(TrocarTermoDaPessoaCommand),
        [Acao(typeof(PessoasDaPortariaController), nameof(PessoasDaPortariaController.AlterarContato))] = typeof(AlterarContatoDaPessoaCommand),
        [Acao(typeof(PessoasDaPortariaController), nameof(PessoasDaPortariaController.AtualizarEmailInstitucional))] = typeof(AtualizarEmailInstitucionalDaPessoaCommand),
        [Acao(typeof(PessoasDaPortariaController), nameof(PessoasDaPortariaController.ObterTermo))] = typeof(ObterTermoDaPessoaQuery),
        [Acao(typeof(PessoasDaPortariaController), nameof(PessoasDaPortariaController.Retirar))] = typeof(RetirarPessoaDaPortariaCommand),
    };

    /// <summary>
    /// Actions de qualquer pessoa autenticada: pedir acesso não dá acesso, porque o filtro é a aprovação; o aceite é só
    /// do beneficiário nomeado, conferido pelo e-mail verificado do token; anexar e cancelar são só do solicitante,
    /// antes da primeira decisão; o Termo de Confidencialidade e Responsabilidade, texto institucional sem dado pessoal, é lido por quem vai
    /// pedir ou aceitar; as permissões efetivas são as do próprio token de quem consulta.
    /// </summary>
    internal static readonly HashSet<string> DePessoaAutenticada = new(StringComparer.Ordinal)
    {
        Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Criar)),
        Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Aceitar)),
        Acao(typeof(AnexosDoPedidoController), nameof(AnexosDoPedidoController.EnviarAnexo)),
        Acao(typeof(AnexosDoPedidoController), nameof(AnexosDoPedidoController.ConfirmarAnexo)),
        Acao(typeof(AceitesDoTermoController), nameof(AceitesDoTermoController.ListarAceitesPendentes)),
        Acao(typeof(AceitesDoTermoController), nameof(AceitesDoTermoController.AceitarVersaoDoTermoDeResponsabilidade)),
        Acao(typeof(TermosDeResponsabilidadeController), nameof(TermosDeResponsabilidadeController.ObterTermoDeResponsabilidadeVigente)),
        Acao(typeof(TermosDeResponsabilidadeController), nameof(TermosDeResponsabilidadeController.ObterVersaoDoTermoDeResponsabilidade)),
        Acao(typeof(PedidosDeConcessaoController), nameof(PedidosDeConcessaoController.Cancelar)),
        Acao(typeof(PermissoesController), nameof(PermissoesController.ConsultarEfetivas)),
    };

    /// <summary>
    /// Actions do titular: agem sobre a inscrição de quem chama, que o handler resolve pelo CPF do token; o que não
    /// é dele responde como o que não existe.
    /// </summary>
    internal static readonly HashSet<string> DoTitular = new(StringComparer.Ordinal)
    {
        // O convite é da pessoa convidada: a referência e o CPF da conta casam na mesma busca, e toda recusa responde igual,
        // sem revelar se a referência existe.
        Acao(typeof(ConvitesDeAssinanteController), nameof(ConvitesDeAssinanteController.Consultar)),
        Acao(typeof(ConvitesDeAssinanteController), nameof(ConvitesDeAssinanteController.Confirmar)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.Obter)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.ObterFormularios)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.Avaliar)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.Iniciar)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.SalvarRascunho)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.Descartar)),
        // O serviço de acesso confere a titularidade da inscrição antes do descarte da correção.
        Acao(typeof(InscricoesController), nameof(InscricoesController.DescartarCorrecaoPendente)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.Cancelar)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.Submeter)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.ObterComprovanteDaInscricao)),
        Acao(typeof(InscricoesController), nameof(InscricoesController.MinhasInscricoes)),
        Acao(typeof(MinhasDesignacoesController), nameof(MinhasDesignacoesController.Listar)),
        Acao(typeof(ManifestacaoDeInteresseDoCandidatoController), nameof(ManifestacaoDeInteresseDoCandidatoController.Obter)),
        Acao(typeof(ManifestacaoDeInteresseDoCandidatoController), nameof(ManifestacaoDeInteresseDoCandidatoController.Confirmar)),
        Acao(typeof(DocumentosDaInscricaoController), nameof(DocumentosDaInscricaoController.IniciarEnvio)),
        Acao(typeof(DocumentosDaInscricaoController), nameof(DocumentosDaInscricaoController.ConfirmarEnvio)),
        Acao(typeof(DocumentosDaInscricaoController), nameof(DocumentosDaInscricaoController.Acesso)),
        Acao(typeof(DocumentosDaInscricaoController), nameof(DocumentosDaInscricaoController.RemoverArquivo)),
        // As convocações se leem e se preenchem pela inscrição de quem chama; a de outra pessoa responde como inexistente.
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.Listar)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.ListarPedidosDeReenvio)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.ObterFormulario)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.Avaliar)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.SalvarRascunho)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.Enviar)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.ObterComprovante)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.VerificarVinculo)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.DescartarCorrecaoPendente)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.PedirCodigoDoEmail)),
        Acao(typeof(ConvocacoesDaInscricaoController), nameof(ConvocacoesDaInscricaoController.ConfirmarEmail)),
        Acao(typeof(DocumentosDaConvocacaoController), nameof(DocumentosDaConvocacaoController.IniciarEnvio)),
        Acao(typeof(DocumentosDaConvocacaoController), nameof(DocumentosDaConvocacaoController.ConfirmarEnvio)),
        Acao(typeof(DocumentosDaConvocacaoController), nameof(DocumentosDaConvocacaoController.RemoverArquivo)),
        Acao(typeof(SessoesDaInscricaoController), nameof(SessoesDaInscricaoController.Listar)),

        Acao(typeof(RecursosDaInscricaoController), nameof(RecursosDaInscricaoController.Listar)),
        Acao(typeof(RecursosDaInscricaoController), nameof(RecursosDaInscricaoController.ObterFormulario)),
        Acao(typeof(RecursosDaInscricaoController), nameof(RecursosDaInscricaoController.Obter)),
        Acao(typeof(RecursosDaInscricaoController), nameof(RecursosDaInscricaoController.ListarVersoes)),
        Acao(typeof(RecursosDaInscricaoController), nameof(RecursosDaInscricaoController.ObterComprovante)),
        Acao(typeof(RecursosDaInscricaoController), nameof(RecursosDaInscricaoController.Apresentar)),
        Acao(typeof(RecursosDaInscricaoController), nameof(RecursosDaInscricaoController.Alterar)),
        Acao(typeof(DocumentosDoRecursoController), nameof(DocumentosDoRecursoController.IniciarEnvio)),
        Acao(typeof(DocumentosDoRecursoController), nameof(DocumentosDoRecursoController.ConfirmarEnvio)),
        Acao(typeof(DocumentosDoRecursoController), nameof(DocumentosDoRecursoController.Acesso)),
        Acao(typeof(DocumentosDoRecursoController), nameof(DocumentosDoRecursoController.RetirarArquivo)),
        Acao(typeof(ResultadosDaInscricaoController), nameof(ResultadosDaInscricaoController.Listar)),
    };

    internal static string Acao(Type controller, string acao) => $"{controller.FullName}.{acao}";
}
