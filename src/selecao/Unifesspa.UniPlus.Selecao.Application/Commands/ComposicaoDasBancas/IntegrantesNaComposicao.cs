namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record IncluirIntegranteNaComposicaoCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId,
    Guid? PessoaDaPortariaId, TitularidadeNaBanca? Titularidade, FuncaoNaBanca? Funcao,
    DateTimeOffset? VigenteDe, DateTimeOffset? VigenteAte) : ICommand<Result<Guid>>;

public sealed record RetirarIntegranteDaComposicaoCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId,
    Guid DesignacaoId) : ICommand<Result>;

public sealed class IntegrantesNaComposicaoHandler(ComposicaoDaBancaSobTrava sobTrava, IComposicaoDaBancaRepository repositorio,
    IInscricaoDoSujeitoNoProcesso inscricoes, LeituraDaDesignacao leitura, EscolhaNaPortaria escolhas, IUnitOfWork unidade)
{
    public async Task<Result<Guid>> Handle(IncluirIntegranteNaComposicaoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<ComposicaoDaBanca> aberta = await sobTrava.AbrirEmMontagemAsync(
            new(comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId),
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId), cancellationToken).ConfigureAwait(false);
        return aberta.IsFailure ? Result<Guid>.Failure(aberta.Error!) :
            await IncluirAsync(comando, aberta.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Guid>> IncluirAsync(IncluirIntegranteNaComposicaoCommand comando,
        ComposicaoDaBanca composicao, CancellationToken cancellationToken)
    {
        Result<BancasPublicadas?> publicadas = await leitura.BancasPublicadasAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (publicadas.IsFailure)
        {
            return Result<Guid>.Failure(publicadas.Error!);
        }

        Escolha escolha = await escolhas.EscolherAsync(comando.ProcessoId, comando.PessoaDaPortariaId,
            publicadas.Value?.AnaliseDaBanca(comando.BancaId), cancellationToken).ConfigureAwait(false);
        List<FieldError> erros = await ErrosDaInclusaoAsync(comando, composicao, escolha, publicadas.Value, cancellationToken).ConfigureAwait(false);

        return erros.Count > 0
            ? Result<Guid>.ValidationFailure(erros)
            : await GravarAsync(comando, composicao, escolha, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<FieldError>> ErrosDaInclusaoAsync(IncluirIntegranteNaComposicaoCommand comando,
        ComposicaoDaBanca composicao, Escolha escolha, BancasPublicadas? publicadas, CancellationToken cancellationToken)
    {
        PessoaDaBanca? pessoa = escolha.Pessoa?.Pessoa;
        List<FieldError> erros = [.. escolha.Recusas, .. ErrosDoInicio(comando),
            .. composicao.ConferirInclusao(pessoa, comando.Titularidade, comando.Funcao, comando.VigenteDe, comando.VigenteAte)];
        if (pessoa is not null && await inscricoes.TemInscricaoEnviadaAsync(pessoa.Emissor, pessoa.ContaId, comando.ProcessoId, cancellationToken).ConfigureAwait(false))
        {
            erros.Add(new(null, ComposicaoDaBancaErrors.ImpedidaPorInscricaoNoProcesso()));
        }

        if (pessoa is not null && publicadas is not null)
        {
            FieldError? paralela = await ErroDeBancaParalelaAsync(comando, pessoa, publicadas, cancellationToken).ConfigureAwait(false);
            if (paralela is not null) { erros.Add(paralela); }
        }
        return erros;
    }

    private async Task<FieldError?> ErroDeBancaParalelaAsync(IncluirIntegranteNaComposicaoCommand comando,
        PessoaDaBanca pessoa, BancasPublicadas publicadas, CancellationToken cancellationToken)
    {
        if (comando.Titularidade != TitularidadeNaBanca.Titular || comando.VigenteDe is not { } inicio ||
            comando.VigenteAte <= inicio || publicadas.Bancas.Buscar(comando.BancaId) is not { } banca) { return null; }
        AtuacaoEmBancaParalela.ContextoDosTitulares contexto = await leitura.TitularesEmOutrasBancasAsync(
            comando.ProcessoId, publicadas, banca, [pessoa], cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> nomes = AtuacaoEmBancaParalela.BancasDaTitular(contexto, pessoa, inicio, comando.VigenteAte);
        return nomes.Count == 0 ? null : new(EscolhaNaPortaria.Campo, ComposicaoDaBancaErrors.PessoaEmBancaParalela(nomes));
    }

    private async Task<Result<Guid>> GravarAsync(IncluirIntegranteNaComposicaoCommand comando, ComposicaoDaBanca composicao,
        Escolha escolha, CancellationToken cancellationToken)
    {
        DesignacaoNaBanca linha = composicao.Incluir(escolha.Pessoa!.Pessoa, comando.Titularidade!.Value, comando.Funcao!.Value,
            comando.VigenteDe!.Value, comando.VigenteAte).Value!;
        linha.EscolhidaNaPortaria(escolha.Portaria!.Id);
        repositorio.Adicionar(linha);
        Result gravacao = await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);

        return gravacao.IsFailure ? Result<Guid>.Failure(gravacao.Error!) : Result<Guid>.Success(linha.Id);
    }

    private static IEnumerable<FieldError> ErrosDoInicio(IncluirIntegranteNaComposicaoCommand comando)
    {
        if (comando.VigenteDe is null) { yield return new("vigenteDe", ComposicaoDaBancaErrors.InicioDaVigenciaObrigatorio()); }
    }

    public async Task<Result> Handle(RetirarIntegranteDaComposicaoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<ComposicaoDaBanca> aberta = await sobTrava.AbrirEmMontagemAsync(
            new(comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId),
            ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(comando.DesignacaoId), cancellationToken).ConfigureAwait(false);
        if (aberta.IsFailure) { return Result.Failure(aberta.Error!); }
        Result<DesignacaoNaBanca> resultado = aberta.Value!.Retirar(comando.DesignacaoId);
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
