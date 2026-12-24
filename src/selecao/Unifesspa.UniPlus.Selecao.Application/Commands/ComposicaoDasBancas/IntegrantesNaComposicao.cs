namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record IncluirIntegranteNaComposicaoCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId,
    string? Emissor, string? ContaId, string? Nome, TitularidadeNaBanca? Titularidade, FuncaoNaBanca? Funcao,
    DateTimeOffset? VigenteDe, DateTimeOffset? VigenteAte) : ICommand<Result<Guid>>;

public sealed record RetirarIntegranteDaComposicaoCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId,
    Guid DesignacaoId) : ICommand<Result>;

public sealed class IntegrantesNaComposicaoHandler(IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases,
    IComposicaoDaBancaRepository repositorio, IInscricaoDoSujeitoNoProcesso inscricoes, IUnitOfWork unidade)
{
    public async Task<Result<Guid>> Handle(IncluirIntegranteNaComposicaoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), (comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId), PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return Result<Guid>.Failure(resultadoDoAcesso.Error!); }
        ComposicaoDaBanca? composicao = await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(comando.ProcessoId, comando.FaseId,
            comando.EtapaId, comando.BancaId, cancellationToken).ConfigureAwait(false);
        if (composicao is null) { return Result<Guid>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId)); }
        return await IncluirAposAcessoAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Guid>> IncluirAposAcessoAsync(IncluirIntegranteNaComposicaoCommand comando,
        ComposicaoDaBanca composicao, CancellationToken cancellationToken)
    {
        bool identificacaoValida = PessoaDaBanca.IdentificadorValido(comando.Emissor) && PessoaDaBanca.IdentificadorValido(comando.ContaId);
        PessoaDaBanca? pessoa = identificacaoValida ? new(comando.Emissor!, comando.ContaId!, comando.Nome) : null;
        List<FieldError> erros = [.. ErrosDaIdentificacao(comando), .. ErrosDoInicio(comando),
            .. composicao.ConferirInclusao(pessoa, comando.Titularidade, comando.Funcao, comando.VigenteDe, comando.VigenteAte)];
        if (pessoa is not null && await inscricoes.TemInscricaoEnviadaAsync(pessoa.Emissor, pessoa.ContaId, comando.ProcessoId, cancellationToken).ConfigureAwait(false))
        {
            erros.Add(new(null, ComposicaoDaBancaErrors.ImpedidaPorInscricaoNoProcesso()));
        }
        if (erros.Count > 0) { return Result<Guid>.ValidationFailure(erros); }
        Result<DesignacaoNaBanca> resultado = composicao.Incluir(pessoa!, comando.Titularidade!.Value, comando.Funcao!.Value, comando.VigenteDe!.Value, comando.VigenteAte);
        repositorio.Adicionar(resultado.Value!);
        Result gravacao = await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
        return gravacao.IsFailure ? Result<Guid>.Failure(gravacao.Error!) : Result<Guid>.Success(resultado.Value!.Id);
    }

    private static IEnumerable<FieldError> ErrosDaIdentificacao(IncluirIntegranteNaComposicaoCommand comando)
    {
        if (!PessoaDaBanca.IdentificadorValido(comando.Emissor)) { yield return new("emissor", ComposicaoDaBancaErrors.IdentificacaoDaPessoaInvalida()); }
        if (!PessoaDaBanca.IdentificadorValido(comando.ContaId)) { yield return new("contaId", ComposicaoDaBancaErrors.IdentificacaoDaPessoaInvalida()); }
    }

    private static IEnumerable<FieldError> ErrosDoInicio(IncluirIntegranteNaComposicaoCommand comando)
    {
        if (comando.VigenteDe is null) { yield return new("vigenteDe", ComposicaoDaBancaErrors.InicioDaVigenciaObrigatorio()); }
    }

    public async Task<Result> Handle(RetirarIntegranteDaComposicaoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), (comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId), PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(comando.DesignacaoId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return resultadoDoAcesso; }
        ComposicaoDaBanca? composicao = await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(comando.ProcessoId, comando.FaseId,
            comando.EtapaId, comando.BancaId, cancellationToken).ConfigureAwait(false);
        if (composicao is null) { return Result.Failure(ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(comando.DesignacaoId)); }
        Result<DesignacaoNaBanca> resultado = composicao.Retirar(comando.DesignacaoId);
        if (resultado.IsFailure) { return FalhaDaRetirada(resultado.Errors); }
        repositorio.Remover(resultado.Value!);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static Result FalhaDaRetirada(IReadOnlyList<FieldError> erros) =>
        erros.Count == 1 && erros[0].Error.Code == ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada
            ? Result.Failure(erros[0].Error)
            : Result.ValidationFailure(erros);

}
