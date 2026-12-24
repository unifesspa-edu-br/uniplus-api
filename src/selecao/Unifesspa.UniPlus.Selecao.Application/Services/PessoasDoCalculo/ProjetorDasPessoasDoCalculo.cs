namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Decide o que quem consulta as pessoas de um cálculo pode ver delas e registra o acesso. A decisão tem duas partes porque a permissão que o
/// nome pede depende das versões publicadas do processo, e nada é lido antes de a consulta ser autorizada.
/// </summary>
public sealed class ProjetorDasPessoasDoCalculo(
    ProjetorDeItens projetor, IVerificadorDeAcesso verificador, AcessoAsInscricoesExibidas acesso, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope codecs)
{
    private static readonly (NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao) DadoDaConsulta = (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno);

    /// <summary>
    /// Autoriza a consulta antes de qualquer leitura. A recusa dela e a do filtro que revela dado sensível ficam registradas; o campo que
    /// apenas não aparece, não.
    /// </summary>
    internal async Task<Result> AutorizarAsync(
        Guid processoSeletivoId, UnidadeDaFase fase, FiltroDasPessoasDoCalculo filtro, CancellationToken cancellationToken)
    {
        ResourceContext classificacao = AcessoAoProcesso.ResourceDaClassificacao(fase, processoSeletivoId);
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(
            new PortaDasPessoasDoCalculo(DoNome: null), classificacao, [DadoDaConsulta], cancellationToken).ConfigureAwait(false);
        Result<DecisaoPermitida> consulta = await ExigirAConsultaAsync(decisoes, classificacao, cancellationToken).ConfigureAwait(false);
        if (consulta.IsFailure) return Result.Failure(consulta.Error!);
        return filtro.RevelaDadoSensivel ? await ExigirOsSensiveisAsync(classificacao, cancellationToken).ConfigureAwait(false) : Result.Success();
    }

    /// <summary>
    /// Decide o que a consulta mostra das pessoas de um cálculo. Avalia sem registrar: a consulta que não mostra ninguém não é acesso ao dado
    /// de ninguém.
    /// </summary>
    internal Task<DecisoesDaProjecao> DecidirAsync(Guid processoSeletivoId, UnidadeDaFase fase, CancellationToken cancellationToken) =>
        DecidirSobreAsync(processoSeletivoId, AcessoAoProcesso.ResourceDaClassificacao(fase, processoSeletivoId), cancellationToken);

    /// <summary>
    /// O mesmo que <see cref="DecidirAsync"/>, para a lista já lida: recusa se a permissão da consulta ou a do filtro foi retirada desde que
    /// <see cref="AutorizarAsync"/> autorizou o pedido.
    /// </summary>
    internal async Task<Result<DecisoesDaProjecao>> DecidirDaListaAsync(
        Guid processoSeletivoId, UnidadeDaFase fase, FiltroDasPessoasDoCalculo filtro, CancellationToken cancellationToken)
    {
        ResourceContext classificacao = AcessoAoProcesso.ResourceDaClassificacao(fase, processoSeletivoId);
        DecisoesDaProjecao decisoes = await DecidirSobreAsync(processoSeletivoId, classificacao, cancellationToken).ConfigureAwait(false);
        Result<DecisaoPermitida> consulta = await ExigirAConsultaAsync(decisoes, classificacao, cancellationToken).ConfigureAwait(false);
        if (consulta.IsFailure) return Result<DecisoesDaProjecao>.Failure(consulta.Error!);
        if (!filtro.RevelaDadoSensivel || decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel) is not null)
            return Result<DecisoesDaProjecao>.Success(decisoes);
        Result doFiltro = await ExigirOsSensiveisAsync(classificacao, cancellationToken).ConfigureAwait(false);
        return doFiltro.IsSuccess ? Result<DecisoesDaProjecao>.Success(decisoes) : Result<DecisoesDaProjecao>.Failure(doFiltro.Error!);
    }

    /// <summary>O mesmo que <see cref="DecidirAsync"/>, sobre a inscrição de uma pessoa: é a ela que o registro do detalhe se refere.</summary>
    internal async Task<Result<DecisoesDaProjecao>> DecidirDaPessoaAsync(
        Guid processoSeletivoId, UnidadeDaFase fase, Guid inscricaoId, CancellationToken cancellationToken)
    {
        ResourceContext inscricao = AcessoAoProcesso.ResourceDaInscricao(fase.UnidadeId, processoSeletivoId, inscricaoId);
        DecisoesDaProjecao decisoes = await DecidirSobreAsync(processoSeletivoId, inscricao, cancellationToken).ConfigureAwait(false);
        Result<DecisaoPermitida> consulta = await ExigirAConsultaAsync(decisoes, inscricao, cancellationToken).ConfigureAwait(false);
        return consulta.IsSuccess
            ? Result<DecisoesDaProjecao>.Success(decisoes)
            : Result<DecisoesDaProjecao>.Failure(consulta.Error!);
    }

    /// <summary>Um registro por pessoa da lista, com a decisão do dado mais protegido que a resposta mostra, como na listagem de inscrições.</summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro não foi gravado, e nada pode ser respondido.</exception>
    internal Task RegistrarCadaPessoaAsync(DecisoesDaProjecao decisoes, IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken)
    {
        DecisaoPermitida permitida = decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel)
            ?? decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Identificador)
            ?? decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno)
            ?? throw new InvalidOperationException("A consulta das pessoas do cálculo não foi autorizada.");
        return acesso.RegistrarAsync(permitida, inscricoes, cancellationToken);
    }

    /// <summary>Um registro por classe de proteção que o detalhe de uma pessoa mostra, numa gravação só.</summary>
    /// <param name="decisoes">As de <see cref="DecidirDaPessoaAsync"/>.</param>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro não foi gravado, e nada pode ser respondido.</exception>
    internal Task RegistrarCadaClasseAsync(DecisoesDaProjecao decisoes, CancellationToken cancellationToken) =>
        // O nome classificado como sensível pede a mesma permissão dos demais dados sensíveis: é uma classe só.
        verificador.RegistrarDesfechoAsync([.. decisoes.Permitidas.DistinctBy(static permitida => permitida.Requisito.Permissao)],
            IntencaoDoRegistro.Projecao, cancellationToken);

    private async Task<DecisoesDaProjecao> DecidirSobreAsync(Guid processoSeletivoId, ResourceContext resource, CancellationToken cancellationToken)
    {
        LeituraDasVersoes versoes = await VersoesDoProcessoNaListagem.LerAsync(processoSeletivoId, processos, codecs, cancellationToken).ConfigureAwait(false);
        return await projetor.DecidirAsync(new PortaDasPessoasDoCalculo(PermissaoDoNome(versoes)), resource,
            ProtecaoDeclaradaNoDto.Pares<PessoaNoCalculoDto>().Append(DadoDaConsulta), cancellationToken).ConfigureAwait(false);
    }

    private Task<Result<DecisaoPermitida>> ExigirAConsultaAsync(DecisoesDaProjecao decisoes, ResourceContext resource, CancellationToken cancellationToken) =>
        acesso.DecidirAsync(decisoes.DecisaoDo(DadoDaConsulta.Natureza, DadoDaConsulta.Classificacao),
            PermissaoSelecao.ClassificacaoConsultar.Requisito, resource, cancellationToken);

    private async Task<Result> ExigirOsSensiveisAsync(ResourceContext classificacao, CancellationToken cancellationToken)
    {
        PermissionRequirement sensiveis = PermissaoSelecao.DadosSensiveisConsultar.Requisito;
        ResultadoDoAcesso acessoAosSensiveis = await verificador.ExigirAsync(
            sensiveis, classificacao.ComSensibilidade(sensiveis.Sensibilidade), cancellationToken).ConfigureAwait(false);
        return acessoAosSensiveis == ResultadoDoAcesso.Permitido ? Result.Success() : Result.Failure(AcessoAoProcesso.Recusa(acessoAosSensiveis));
    }

    /// <summary>
    /// A permissão da classe mais alta entre a de identificador, que o nome tem na resposta, e as que as versões do processo congelaram para
    /// ele: as pessoas de um cálculo podem ter se inscrito em versões diferentes da que ele leu. Nula quando o nome é sensível e alguma versão
    /// não tem a base legal: ninguém o vê.
    /// </summary>
    private static PermissionRequirement? PermissaoDoNome(LeituraDasVersoes versoes)
    {
        if (!versoes.NomeEntraNosPares) return null;
        return (versoes.ClassificacaoDoNome == ClassificacaoDeProtecao.Sensivel
            ? PermissaoSelecao.DadosSensiveisConsultar : PermissaoSelecao.DadosIdentificadoresConsultar).Requisito;
    }
}

/// <summary>A permissão da consulta libera o resultado de cada pessoa; o nome e o que indica a modalidade pedem a permissão da classe.</summary>
/// <param name="DoNome">A permissão que o nome pede, o único campo da resposta declarado como identificador; nula quando ninguém o vê.</param>
internal sealed record PortaDasPessoasDoCalculo(PermissionRequirement? DoNome) : IPortaDePermissaoPorPar
{
    public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) => (natureza, classificacao) switch
    {
        (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno) => PermissaoSelecao.ClassificacaoConsultar.Requisito,
        (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Identificador) => DoNome,
        (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel) => PermissaoSelecao.DadosSensiveisConsultar.Requisito,
        _ => null,
    };
}
