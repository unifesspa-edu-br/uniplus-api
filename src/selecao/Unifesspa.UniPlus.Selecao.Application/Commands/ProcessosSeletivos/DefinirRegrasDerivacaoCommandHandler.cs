namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.Services;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

/// <summary>
/// Handler do <see cref="DefinirRegrasDerivacaoCommand"/>: substitui integralmente as
/// regras de derivação de um processo em rascunho. A leitura e a conferência das derivações
/// (<see cref="ResolucaoDasDerivacoes"/>) acumulam as recusas (ADR-0125) através de todas as configurações e
/// regras: a forma da configuração, das regras e das condições e, na Application, que tem acesso ao vocabulário
/// cross-módulo (ADR-0056), a semântica que o domínio não alcança — o dado alvo é <b>derivado com binding de
/// regra de derivação</b>; cada condição <c>quando</c> valida operador × domínio × valor do dado citado, contra a
/// oferta do próprio processo para os domínios dinâmicos; todo dado citado está disponível na configuração final
/// (coletado ou derivado no processo); e o código contribuído pertence ao domínio do dado. A modalidade do
/// candidato e a opção pelas cotas da lei vêm da oferta de vagas e são recusadas como forma. O guard de rascunho é
/// do agregado (<see cref="ProcessoSeletivo.DefinirRegrasDerivacao"/>).
/// </summary>
public static class DefinirRegrasDerivacaoCommandHandler
{
    public static async Task<Result> Handle(
        DefinirRegrasDerivacaoCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(dadoCandidatoReader);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<ProcessoSeletivo> obtido = await ProcessoSeletivoEmEdicao.ObterAsync(processoSeletivoRepository, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return obtido.IsFailure
            ? Result.Failure(obtido.Error!)
            : await DefinirEGravarAsync(obtido.Value!, command, dadoCandidatoReader, modalidadeReader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> DefinirEGravarAsync(
        ProcessoSeletivo processo,
        DefinirRegrasDerivacaoCommand command,
        IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> dados = await dadoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false);
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(processo, dados, await DescricoesDasModalidades.LerAsync(modalidadeReader, cancellationToken).ConfigureAwait(false));
        return await DefinirNoProcesso(processo, command.Configuracoes, contexto, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> DefinirNoProcesso(ProcessoSeletivo processo, IReadOnlyList<ConfiguracaoDerivacaoInput> entradas,
        ContextoDoCatalogo contexto, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        List<ResolucaoDaDerivacao> resolvidas = ResolucaoDasDerivacoes.Resolver(processo, entradas, contexto);
        List<FieldError> recusas = Recusas(processo, contexto, resolvidas);
        Result definido = recusas.Count > 0 ? Result.ValidationFailure(recusas)
            : processo.DefinirRegrasDerivacao([.. resolvidas.Select(static r => r.Configuracao).OfType<ConfiguracaoDerivacaoDado>()]);
        if (definido.IsSuccess)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }

        return definido;
    }

    private static List<FieldError> Recusas(ProcessoSeletivo processo, ContextoDoCatalogo contexto, List<ResolucaoDaDerivacao> resolvidas)
    {
        List<FieldError> recusas = [.. ResolucaoDasDerivacoes.RecusasPorGrupo(resolvidas, static (erro, i) => erro.NoCaminhoDe($"configuracoes[{i}]"))];
        recusas.AddRange(ConferenciaDeVinculoNovo.ConferirNosCampos(contexto.Dados, ReferenciasVivas.Vinculos(processo.Declaracao()),
            [.. resolvidas.Select(static (r, i) => new VinculosDoCampo($"configuracoes[{i}]", r.Vinculos))]));
        recusas.AddRange(RegrasDaColeta.ConferirCodigosDasDerivacoes(processo.Declaracao(),
            [.. resolvidas.Select(static r => r.DadoAlvoAceito)], static i => $"[{i}].codigoDado").Errors);
        return recusas;
    }
}

/// <summary>
/// Política de derivabilidade de um dado. Só pode ter regras de derivação configuradas
/// o dado de <c>Origem = CALCULADO</c> cujo binding é o da própria regra de derivação
/// (<c>REGRA_DE_CALCULO:{codigo}</c>). Um dado declarado, ou derivado por outro mecanismo (ex.:
/// computado de atributo do candidato), não é alvo de configuração de regras.
/// </summary>
internal static class DerivabilidadeDeDado
{
    public const string DadoDesconhecido = ConfiguracaoDerivacaoDadoErrorCodes.DadoDesconhecido;
    public const string DadoNaoDerivavel = "ConfiguracaoDerivacaoDado.DadoNaoDerivavel";
    public const string ContribuicaoIncoerenteComODominio = "ConfiguracaoDerivacaoDado.ContribuicaoIncoerenteComODominio";

    /// <summary>
    /// O derivado por regra é categórico, por união dos códigos contribuídos, ou booleano,
    /// verdadeiro quando alguma regra ativa (ADR-0136).
    /// </summary>
    public static bool EhAlvoDeDerivacao(DadoCandidatoView dado)
    {
        ArgumentNullException.ThrowIfNull(dado);

        return dado.OrigemValor == OrigemDado.Calculado
            && dado.DominioValor is TipoDoDado.Opcao or TipoDoDado.SimOuNao
            && string.Equals(dado.Binding, VinculoDeDado.De(MecanismoDoVinculo.RegraDeDerivacao, dado.Codigo), StringComparison.Ordinal);
    }
}
