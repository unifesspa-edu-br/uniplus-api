namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Decide o que quem consulta as pessoas de um cálculo pode ver delas e registra o acesso a cada uma.</summary>
public sealed class ProjetorDasPessoasDoCalculo(ProjetorDeItens projetor, IVerificadorDeAcesso verificador)
{
    private static readonly PortaDasPessoasDoCalculo Porta = new();

    /// <summary>Avalia sem registrar: a consulta que não mostra ninguém não é acesso ao dado de ninguém.</summary>
    internal Task<DecisoesDaProjecao> DecidirAsync(Guid processoSeletivoId, UnidadeDaFase fase, CancellationToken cancellationToken) =>
        projetor.DecidirAsync(Porta, AcessoAoProcesso.ResourceDaClassificacao(fase, processoSeletivoId),
            ProtecaoDeclaradaNoDto.Pares<PessoaDoCalculoDto>().Append((NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno)), cancellationToken);

    /// <summary>
    /// Decide a consulta antes de qualquer leitura. O filtro que revela dado sensível é um pedido que pode ser recusado, e a recusa fica
    /// registrada; o campo que apenas não aparece, não.
    /// </summary>
    internal async Task<Result<DecisoesDaProjecao>> AutorizarAsync(
        Guid processoSeletivoId, UnidadeDaFase fase, FiltroDasPessoasDoCalculo filtro, CancellationToken cancellationToken)
    {
        DecisoesDaProjecao decisoes = await DecidirAsync(processoSeletivoId, fase, cancellationToken).ConfigureAwait(false);
        if (!decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno))
            return Result<DecisoesDaProjecao>.Failure(AcessoAoProcesso.NaoEncontrado());
        if (!filtro.RevelaDadoSensivel) return Result<DecisoesDaProjecao>.Success(decisoes);
        PermissionRequirement sensiveis = PermissaoSelecao.DadosSensiveisConsultar.Requisito;
        ResultadoDoAcesso acesso = await verificador.ExigirAsync(sensiveis,
            AcessoAoProcesso.ResourceDaClassificacao(fase, processoSeletivoId).ComSensibilidade(sensiveis.Sensibilidade), cancellationToken).ConfigureAwait(false);
        return acesso == ResultadoDoAcesso.Permitido
            ? Result<DecisoesDaProjecao>.Success(decisoes)
            : Result<DecisoesDaProjecao>.Failure(AcessoAoProcesso.Recusa(acesso));
    }

    /// <summary>Um registro por pessoa, com a decisão do dado mais protegido que a resposta mostra, como na listagem de inscrições.</summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro não foi gravado, e nada pode ser respondido.</exception>
    internal async Task RegistrarAsync(DecisoesDaProjecao decisoes, IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken)
    {
        if (inscricoes.Count == 0) return;
        DecisaoPermitida permitida = decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel)
            ?? decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Identificador)
            ?? decisoes.DecisaoDo(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno)
            ?? throw new InvalidOperationException("A consulta das pessoas do cálculo não foi autorizada.");
        await verificador.RegistrarParaCadaAsync(
            permitida, ResourceTiposSelecao.Inscricao, inscricoes, resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>A permissão da consulta libera o resultado de cada pessoa; o nome e o que indica a modalidade pedem a permissão da classe.</summary>
internal sealed class PortaDasPessoasDoCalculo : IPortaDePermissaoPorPar
{
    public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) => (natureza, classificacao) switch
    {
        (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno) => PermissaoSelecao.ClassificacaoConsultar.Requisito,
        (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Identificador) => PermissaoSelecao.DadosIdentificadoresConsultar.Requisito,
        (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel) => PermissaoSelecao.DadosSensiveisConsultar.Requisito,
        _ => null,
    };
}
