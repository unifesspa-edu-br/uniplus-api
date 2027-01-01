namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Assinantes;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

/// <summary>
/// Mostra quem assinava cada fase e quem assina no arquivo da retificação, lendo o cadastro atual. É só exibição: nada é
/// decidido por esses nomes. Registra quem consultou antes de ler; sem código a consultar, não registra nem lê.
/// </summary>
public sealed class AssinantesDasFasesNaAnalise(
    LeituraDosAssinantesDaConfiguracao cadastro, IUnidadeReader unidades, RegistroDaLeituraDosAssinantes registro)
{
    private static readonly IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> CadastroVazio = new Dictionary<string, PessoaDoCadastroDeAssinantes>();
    private static readonly IReadOnlyDictionary<Guid, UnidadeDoAssinanteDto> UnidadesVazias = new Dictionary<Guid, UnidadeDoAssinanteDto>();

    internal async Task<Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>>> LerAsync(
        RetificacaoPeloDocumento origem, ProcessoSeletivo processo, CancellationToken ct)
    {
        if (origem.Base.VersaoReidratada.IsFailure)
        {
            return Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>>.Success([]);
        }

        (IReadOnlyList<AssinantesAntesEDepois> fases, IReadOnlyList<string> codigos) = Selecionar(origem, processo);
        return codigos.Count == 0
            ? Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>>.Success(Montar(fases, CadastroVazio, UnidadesVazias))
            : await LerComRegistroAsync(processo, fases, codigos, ct).ConfigureAwait(false);
    }

    private static (IReadOnlyList<AssinantesAntesEDepois> Fases, IReadOnlyList<string> Codigos) Selecionar(
        RetificacaoPeloDocumento origem, ProcessoSeletivo processo)
    {
        ConfiguracaoPublicada daBase = origem.Base.VersaoReidratada.Value!.Configuracao;
        IReadOnlyList<AssinantesAntesEDepois> fases = AssinantesAntesEDepois.Das(
            origem.Documento.Alteracoes, origem.Documento.Declaracoes, daBase.Cronograma.CronogramaFases, processo.CronogramaFases);
        return (fases, [.. fases.SelectMany(fase => fase.Antes.Concat(fase.Agora)).Distinct(StringComparer.Ordinal)]);
    }

    private async Task<Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>>> LerComRegistroAsync(
        ProcessoSeletivo processo, IReadOnlyList<AssinantesAntesEDepois> fases, IReadOnlyList<string> codigos, CancellationToken ct)
    {
        Result registrado = await registro.RegistrarAsync(processo.UnidadeAdministradoraOrigemId, processo.Id, ct).ConfigureAwait(false);
        if (registrado.IsFailure)
        {
            return Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>>.Failure(registrado.Error!);
        }

        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas = await cadastro.LerPessoasAsync(codigos, ct).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, UnidadeDoAssinanteDto> unidadesDosAssinantes = await LerUnidadesAsync(pessoas, ct).ConfigureAwait(false);
        return Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>>.Success(Montar(fases, pessoas, unidadesDosAssinantes));
    }

    private async Task<IReadOnlyDictionary<Guid, UnidadeDoAssinanteDto>> LerUnidadesAsync(
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas, CancellationToken ct)
    {
        Dictionary<Guid, UnidadeDoAssinanteDto> lidas = [];
        foreach (Guid unidadeId in pessoas.Values.Select(static pessoa => pessoa.UnidadeId).Distinct())
        {
            UnidadeView? unidade = await unidades.ObterPorIdSemCacheAsync(unidadeId, ct).ConfigureAwait(false);
            if (unidade is not null) lidas[unidadeId] = new(unidade.Nome, unidade.Sigla);
        }

        return lidas;
    }

    private static IReadOnlyList<AssinantesDaFaseNaRetificacaoDto> Montar(
        IReadOnlyList<AssinantesAntesEDepois> fases, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas,
        IReadOnlyDictionary<Guid, UnidadeDoAssinanteDto> unidades) =>
        [.. fases.Select(fase => new AssinantesDaFaseNaRetificacaoDto(
            fase.ChaveDaFase, fase.NomeDaFase, MontarLista(fase.Antes, pessoas, unidades), MontarLista(fase.Agora, pessoas, unidades)))];

    private static List<AssinanteNaRetificacaoDto> MontarLista(
        IReadOnlyList<string> codigos, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas,
        IReadOnlyDictionary<Guid, UnidadeDoAssinanteDto> unidades)
    {
        List<AssinanteNaRetificacaoDto> lista = [];
        for (int posicao = 0; posicao < codigos.Count; posicao++)
        {
            lista.Add(MontarAssinante(codigos[posicao], posicao + 1, pessoas, unidades));
        }

        return lista;
    }

    private static AssinanteNaRetificacaoDto MontarAssinante(
        string codigo, int posicao, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas,
        IReadOnlyDictionary<Guid, UnidadeDoAssinanteDto> unidades)
    {
        if (!pessoas.TryGetValue(codigo, out PessoaDoCadastroDeAssinantes? pessoa))
        {
            return new(posicao, null, null);
        }

        UnidadeDoAssinanteDto? unidade = unidades.TryGetValue(pessoa.UnidadeId, out UnidadeDoAssinanteDto? encontrada) ? encontrada : null;
        return new(posicao, pessoa.Nome, unidade);
    }
}
