namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Monta as páginas com as recusas acumuladas por página (ADR-0125) e entrega ao processo, que confere
/// a estrutura do formulário, a fase, os itens já definidos e os dados que a exibição de cada seção
/// cita. A semântica da exibição (dado do catálogo, operador e valor do domínio) é conferida aqui,
/// contra o catálogo.
/// </summary>
public static class DefinirFormularioCommandHandler
{
    public static async Task<Result> Handle(
        DefinirFormularioCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(dadoCandidatoReader);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<ProcessoSeletivo> obtido = await ProcessoSeletivoEmEdicao
            .ObterAsync(processoSeletivoRepository, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return obtido.IsFailure
            ? Result.Failure(obtido.Error!)
            : await DefinirESalvarAsync(command, obtido.Value!, dadoCandidatoReader, modalidadeReader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> DefinirESalvarAsync(
        DefinirFormularioCommand command, ProcessoSeletivo processo, IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result definido = await DefinirAsync(command, processo, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
        if (definido.IsSuccess)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }

        return definido;
    }

    private static async Task<Result> DefinirAsync(
        DefinirFormularioCommand command, ProcessoSeletivo processo, IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, CancellationToken cancellationToken)
    {
        Result<CodigoDoFormulario> codigo = CodigoDoFormulario.Criar(command.FormularioCodigo);
        if (codigo.IsFailure)
        {
            return await RecusarCodigoAsync(command, processo, codigo.Error!, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
        }

        (FormularioDeclarado declarado, List<FieldError> recusasDaDeclaracao) = FormularioDeclarado.Declarar(codigo.Value!, command.FaseId, command.Obrigatorio);
        recusasDaDeclaracao.AddRange(RecusaDaEtapaProdutora(command));
        return await LerEGravarAsync(command, declarado, recusasDaDeclaracao, processo, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>As recusas da declaração, as das páginas e as da estrutura acumulam no mesmo <c>errors[]</c>, nessa ordem (ADR-0125).</summary>
    private static async Task<Result> LerEGravarAsync(
        DefinirFormularioCommand command, FormularioDeclarado declarado, List<FieldError> recusasDaDeclaracao, ProcessoSeletivo processo,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, CancellationToken cancellationToken)
    {
        FormularioLido lido = await LerAsync(command, declarado, processo, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
        return recusasDaDeclaracao.Count > 0 || lido.Erros.Count > 0 || lido.RecusasDoVinculoNovo.Count > 0
            ? Result.ValidationFailure([.. recusasDaDeclaracao, .. lido.Erros, .. ConferirEstrutura(command, declarado, processo, lido), .. lido.RecusasDoVinculoNovo])
            : Gravar(command, declarado, processo, lido);
    }

    /// <summary>
    /// As páginas lidas pela forma, o catálogo e as
    /// recusas conferidas contra ele. O formulário que guarda o conjunto básico da inscrição tem a seção reservada dos dados
    /// básicos, a primeira: o que nasce agora nasce também com os itens dela.
    /// </summary>
    private static async Task<FormularioLido> LerAsync(
        DefinirFormularioCommand command, FormularioDeclarado declarado, ProcessoSeletivo processo, IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, CancellationToken cancellationToken)
    {
        bool guardaOConjuntoBasico = ConjuntoBasicoNaInscricao.Guarda(processo.Declaracao(), declarado);
        (IReadOnlyList<PaginaDoFormularioInput>? entradas, List<FieldError> daSecao) = guardaOConjuntoBasico && command.Paginas is { } enviadas
            ? ConjuntoBasicoDaInscricao.MesclarPaginas(enviadas)
            : (command.Paginas, []);
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler(entradas);
        bool criaInscricao = guardaOConjuntoBasico && processo.Declaracao().Coleta.FormularioDe(declarado.Codigo) is null;
        ContextoDoCatalogo contexto = await LerContextoAsync(processo, dadoCandidatoReader, modalidadeReader, cancellationToken).ConfigureAwait(false);
        return LerContraOCatalogo(command, processo, new PaginasEmLeitura(lidas, daSecao, criaInscricao, EscritaDasPaginasDoFormulario.Posicoes(command.Paginas ?? [], lidas.PorPosicao)), contexto);
    }

    private static FormularioLido LerContraOCatalogo(
        DefinirFormularioCommand command, ProcessoSeletivo processo, PaginasEmLeitura paginas, ContextoDoCatalogo contexto)
    {
        Result<ConsequenciaDoDescumprimento?> consequencia = LeituraDaConsequenciaDaFaltaDeEnvio.Ler(command.ConsequenciaDaFaltaDeEnvio);
        List<FieldError> erros = [.. paginas.DaSecao, .. paginas.Lidas.Erros, .. EscritaDasPaginasDoFormulario.ConferirExibicoes(paginas.Lidas, contexto), .. consequencia.Errors];
        ItensLidos? lidosDaCriacao = paginas.CriaInscricao ? LeituraDosItensDoFormulario.Ler(ConjuntoBasicoDaInscricao.Itens, contexto) : null;
        List<DadoColetado>? itensDaCriacao = lidosDaCriacao is null ? null : ResolverItensDaCriacao(lidosDaCriacao, contexto, erros);
        return new FormularioLido(
            paginas, itensDaCriacao, erros, consequencia.Value,
            RecusasDoVinculoNovo(processo, contexto, paginas.Lidas, lidosDaCriacao), CatalogoDosDadosCitadosDoVivo.De(contexto.Dados.Values),
            ResolucaoDosItensNoCatalogo.DadosRecusados(itensDaCriacao is null ? [] : ConjuntoBasicoDaInscricao.Itens, itensDaCriacao ?? [], [], [], erros));
    }

    private static List<DadoColetado> ResolverItensDaCriacao(ItensLidos lidos, ContextoDoCatalogo contexto, List<FieldError> erros)
    {
        (List<DadoColetado> basicos, List<FieldError> errosDosBasicos, _) = EscritaDosItens.Resolver(lidos, contexto);
        erros.AddRange(errosDosBasicos);
        return basicos;
    }

    /// <summary>
    /// O vínculo novo ao catálogo, conferido junto das demais recusas: as exibições lidas de todas as páginas, inclusive as
    /// recusadas, e os dados e as condições dos itens lidos da criação do formulário.
    /// </summary>
    private static List<FieldError> RecusasDoVinculoNovo(ProcessoSeletivo processo, ContextoDoCatalogo contexto, PaginasDoFormularioLidas lidas, ItensLidos? criacao) =>
        [.. ConferenciaDeVinculoNovo.Conferir(
            contexto.Dados,
            ReferenciasVivas.Vinculos(processo.Declaracao()),
            VinculosDeDados.De(
                criacao?.CodigosEnviados ?? [],
                lidas.Exibicoes.SelectMany(static e => e?.Clausulas ?? []).SelectMany(static c => c.Condicoes).Concat(criacao?.CondicoesLidas ?? [])
                    .Select(static c => (c.Dado, c.Valor)))).Errors];

    /// <summary>
    /// As recusas do formulário somam-se às das páginas (ADR-0125). Cada página montada é conferida contra as outras na posição
    /// do pedido. A falta de bloco obrigatório se aponta quando o tipo e o bloco de todas as páginas são
    /// conhecidos; as demais conclusões sobre o formulário inteiro pedem todas as páginas montadas.
    /// </summary>
    private static IEnumerable<FieldError> ConferirEstrutura(DefinirFormularioCommand command, FormularioDeclarado declarado, ProcessoSeletivo processo, FormularioLido lido)
    {
        return RegrasDosFormularios
            .ConferirFormulario(
                processo.Declaracao(), declarado, command.Titulo, lido.Paginas.Lidas.ParaAConferencia, lido.Catalogo, lido.Paginas.Posicoes, new(lido.ItensDaCriacao ?? [], lido.DadosRecusados));
    }

    private static Result Gravar(DefinirFormularioCommand command, FormularioDeclarado declarado, ProcessoSeletivo processo, FormularioLido lido)
    {
        Result definido = processo.DefinirFormulario(declarado, command.Titulo, lido.Paginas.Lidas.Montadas, lido.ItensDaCriacao,
            new(lido.ConsequenciaDaFaltaDeEnvio, command.PrazoDeEnvio, command.EtapaProdutoraChave, command.PermiteEnviarComOCadastroEmAnalise), lido.Catalogo, lido.Paginas.Posicoes);
        return definido.IsFailure ? Result.ValidationFailure(definido.Errors) : Result.Success();
    }

    private static async Task<ContextoDoCatalogo> LerContextoAsync(
        ProcessoSeletivo processo, IDadoCandidatoReader dados, IModalidadeReader modalidades, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await dados.ListarAsync(cancellationToken).ConfigureAwait(false);
        return ContextoDoCatalogo.De(processo, catalogo, await DescricoesDasModalidades.LerAsync(modalidades, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<Result> RecusarCodigoAsync(
        DefinirFormularioCommand command, ProcessoSeletivo processo, DomainError erro, IDadoCandidatoReader dados, IModalidadeReader modalidades, CancellationToken cancellationToken)
    {
        ContextoDoCatalogo contexto = await LerContextoAsync(processo, dados, modalidades, cancellationToken).ConfigureAwait(false);
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler(command.Paginas);
        return Result.ValidationFailure([new("formularioCodigo", erro), .. RecusasSemOCodigo(command, processo, contexto, lidas)]);
    }

    private static List<FieldError> RecusasSemOCodigo(
        DefinirFormularioCommand command, ProcessoSeletivo processo, ContextoDoCatalogo contexto, PaginasDoFormularioLidas lidas)
    {
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        return [.. FormularioDeclarado.RecusasDaDeclaracao(command.Obrigatorio), .. RecusaDaEtapaProdutora(command), .. lidas.Erros,
            .. EscritaDasPaginasDoFormulario.ConferirExibicoes(lidas, contexto),
            .. LeituraDaConsequenciaDaFaltaDeEnvio.Ler(command.ConsequenciaDaFaltaDeEnvio).Errors,
            .. FormaDoCabecalho.ValidarTitulo(command.Titulo), .. RegrasDosFormularios.RecusasDaFase(configuracao, command.FaseId),
            .. (lidas.Enviadas ? RegrasDosFormularios.RecusasDaEstruturaDasPaginas(configuracao, command.FaseId, command.Obrigatorio ?? false, lidas.ComoEnviadas) : []),
            .. RecusasDoVinculoNovo(processo, contexto, lidas, null)];
    }

    private static IEnumerable<FieldError> RecusaDaEtapaProdutora(DefinirFormularioCommand command) =>
        VinculosDaPreAnalise.RecusaDoFormato(command.EtapaProdutoraChave, VinculosDaPreAnalise.CampoDaEtapaProdutora);

    /// <summary>As páginas lidas pela forma, as recusas da seção dos dados básicos e se o formulário nasce com os itens dela.</summary>
    private sealed record PaginasEmLeitura(PaginasDoFormularioLidas Lidas, List<FieldError> DaSecao, bool CriaInscricao, PosicoesEnviadas Posicoes);

    /// <summary>
    /// As páginas lidas por posição, os itens da criação do formulário de inscrição, as recusas da leitura e as do vínculo
    /// novo ao catálogo.
    /// </summary>
    private sealed record FormularioLido(
        PaginasEmLeitura Paginas, List<DadoColetado>? ItensDaCriacao, List<FieldError> Erros,
        ConsequenciaDoDescumprimento? ConsequenciaDaFaltaDeEnvio, List<FieldError> RecusasDoVinculoNovo, CatalogoDosDadosCitados Catalogo,
        IReadOnlySet<string> DadosRecusados);
}

/// <summary>Remove o formulário do código; a regra de só em rascunho é do processo.</summary>
public static class RemoverFormularioCommandHandler
{
    public static async Task<Result> Handle(
        RemoverFormularioCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IDadoCandidatoReader dadoCandidatoReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(dadoCandidatoReader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ProcessoSeletivo? processo = await processoSeletivoRepository.ObterParaMutacaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result removido = processo is null
            ? Result.Failure(AcessoAoProcesso.NaoEncontrado())
            : Remover(processo, command.FormularioCodigo, CatalogoDosDadosCitadosDoVivo.De(await dadoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false)));
        if (removido.IsSuccess)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }

        return removido;
    }

    private static Result Remover(ProcessoSeletivo processo, string formularioCodigo, CatalogoDosDadosCitados catalogo)
    {
        Result<CodigoDoFormulario> codigo = RegrasDosFormularios.CodigoDoCaminho(formularioCodigo);
        return codigo.IsFailure ? Result.Failure(codigo.Error!) : processo.RemoverFormulario(codigo.Value!, catalogo);
    }
}
