namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lista as designações da conta autenticada.</summary>
public sealed class ListarMinhasDesignacoesQueryHandler(
    IMinhasDesignacoes designacoes, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs,
    ICertameDivulgadoRepository certames, ICadastroDaBancaRepository cadastros, IUserContext usuario, TimeProvider relogio)
{
    /// <summary>Consulta as designações da conta e apresenta sua situação no instante da consulta.</summary>
    public async Task<Result<IReadOnlyList<MinhaDesignacaoDto>>> Handle(ListarMinhasDesignacoesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!PessoaDaBanca.IdentificadorValido(usuario.Issuer) || !PessoaDaBanca.IdentificadorValido(usuario.UserId))
        {
            return Result<IReadOnlyList<MinhaDesignacaoDto>>.Failure(new DomainError(InscricaoErrorCodes.ContaIdObrigatorio, "O token precisa trazer o emissor e o claim sub para listar as designações."));
        }
        DateTimeOffset instante = relogio.GetUtcNow();
        PessoaDaBanca pessoa = new(usuario.Issuer ?? string.Empty, usuario.UserId ?? string.Empty);
        IReadOnlyList<MinhaDesignacaoLida> lidas = await designacoes.ListarAsync(pessoa, instante, cancellationToken).ConfigureAwait(false);
        return await ListarAsync(lidas, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<MinhaDesignacaoDto>>> ListarAsync(
        IReadOnlyList<MinhaDesignacaoLida> lidas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IGrouping<Guid, MinhaDesignacaoLida>[] grupos = lidas.GroupBy(static linha => linha.ProcessoId).ToArray();
        Dictionary<Guid, string> nomes = await certames.ObterNomesAsync([.. grupos.Select(static grupo => grupo.Key)], cancellationToken).ConfigureAwait(false);
        List<MinhaDesignacaoDto> resposta = [];
        foreach (IGrouping<Guid, MinhaDesignacaoLida> grupo in grupos)
        {
            Result<IReadOnlyList<MinhaDesignacaoDto>> itens = await ListarDoProcessoAsync(grupo, instante, nomes.GetValueOrDefault(grupo.Key), cancellationToken).ConfigureAwait(false);
            if (itens.IsFailure && itens.Error is { } erro) { return Result<IReadOnlyList<MinhaDesignacaoDto>>.Failure(erro); }
            if (itens.Value is { } encontradas) { resposta.AddRange(encontradas); }
        }
        return Result<IReadOnlyList<MinhaDesignacaoDto>>.Success([.. resposta.OrderBy(Grupo).ThenByDescending(static linha => linha.VigenteDe).ThenBy(static linha => linha.DesignacaoId)]);
    }

    private async Task<Result<IReadOnlyList<MinhaDesignacaoDto>>> ListarDoProcessoAsync(
        IGrouping<Guid, MinhaDesignacaoLida> grupo, DateTimeOffset instante, string? nome, CancellationToken cancellationToken)
    {
        Result<BancasPublicadas?> publicadas = await BancasPublicadasDoProcesso.LerAsync(processos, codecs, grupo.Key, cancellationToken).ConfigureAwait(false);
        if (publicadas.IsFailure && publicadas.Error is { } erro) { return Result<IReadOnlyList<MinhaDesignacaoDto>>.Failure(erro); }
        IReadOnlyDictionary<Guid, CadastroNaRevisao> nomes = await cadastros.ListarParaLeituraAsync(
            grupo.Key, [.. grupo.Select(static linha => linha.BancaId).Distinct()], cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<MinhaDesignacaoDto>>.Success([.. grupo.Select(linha => Projetar(linha, instante, nome, publicadas.Value, nomes))]);
    }

    private static MinhaDesignacaoDto Projetar(MinhaDesignacaoLida linha, DateTimeOffset instante, string? nome,
        BancasPublicadas? publicadas, IReadOnlyDictionary<Guid, CadastroNaRevisao> cadastros) => new(
        linha.Id, new(linha.ProcessoId, nome), Banca(linha.BancaId, publicadas, cadastros),
        CodigoComRotulo<FuncaoNaBanca>.De(linha.Funcao), CodigoComRotulo<TitularidadeNaBanca>.De(linha.Titularidade),
        new(linha.NumeroDaPortaria, linha.DataDaPortaria), linha.VigenteDe, linha.VigenteAte,
        CodigoComRotulo<SituacaoDaMinhaDesignacao>.De(Situacao(linha, instante)), linha.EstaSubstituindo);

    private static BancaDaMinhaDesignacaoDto? Banca(Guid id, BancasPublicadas? publicadas, IReadOnlyDictionary<Guid, CadastroNaRevisao> cadastros)
    {
        AnaliseComBancas? analise = publicadas?.AnalisesComBancas.FirstOrDefault(item => item.TemABanca(id));
        AnaliseDoProcesso? nomePadrao = publicadas?.Analises.FirstOrDefault(item => item.TemABanca(id));
        if (analise is null || nomePadrao is null) { return null; }
        return new(id, cadastros.GetValueOrDefault(id)?.Cadastro.Nome ?? nomePadrao.NomeSemCadastro(id),
            new(analise.Tipo.Codigo.Codigo(), analise.Tipo.Nome), analise.NomeDaFase, analise.NomeDaEtapa);
    }

    private static SituacaoDaMinhaDesignacao Situacao(MinhaDesignacaoLida linha, DateTimeOffset instante) =>
        linha switch
        {
            { Revogada: true } => SituacaoDaMinhaDesignacao.Revogada,
            _ when linha.VigenteDe > instante => SituacaoDaMinhaDesignacao.AindaNaoComecou,
            { Vigente: false } => SituacaoDaMinhaDesignacao.Encerrada,
            { Substituida: true } => SituacaoDaMinhaDesignacao.Substituida,
            _ => SituacaoDaMinhaDesignacao.EmExercicio,
        };

    private static int Grupo(MinhaDesignacaoDto linha) =>
        linha.Situacao.Codigo switch
        {
            string codigo when codigo == SituacaoDaMinhaDesignacao.EmExercicio.Codigo() || codigo == SituacaoDaMinhaDesignacao.Substituida.Codigo() => 0,
            string codigo when codigo == SituacaoDaMinhaDesignacao.AindaNaoComecou.Codigo() => 1,
            _ => 2,
        };
}
