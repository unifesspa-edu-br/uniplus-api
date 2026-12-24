namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma análise a que a convocação ainda precisa ir.</summary>
/// <param name="FaseId">A fase da análise.</param>
/// <param name="EtapaId">A etapa da análise; nula quando a banca é da fase.</param>
/// <param name="PrimeiraBancaId">A primeira banca que o edital declara para a análise, que a identifica.</param>
/// <param name="Bancas">As bancas da análise, na ordem do edital; todas atendem a modalidade da convocação.</param>
internal sealed record AnaliseDevida(Guid FaseId, Guid? EtapaId, Guid PrimeiraBancaId, IReadOnlyList<BancaDaAnalise> Bancas);

/// <param name="Devidas">As análises a que a convocação já pode ir.</param>
/// <param name="SemBancaPrevista">Quantas análises não têm no edital banca que atenda a modalidade da convocação.</param>
/// <param name="EtapasIndeterminadas">Em quantas etapas os dados da inscrição não permitem saber se a pessoa passa.</param>
internal sealed record AnalisesDevidas(IReadOnlyList<AnaliseDevida> Devidas, int SemBancaPrevista, int EtapasIndeterminadas)
{
    internal static AnalisesDevidas Nenhuma { get; } = new([], 0, 0);
}

/// <summary>
/// Apura a que análises uma convocação já pode ir, na versão do edital que a chamada segue: aquelas por que a pessoa passa, com os
/// formulários enviados nesta convocação e a que ela ainda não foi. Não trava nem grava.
/// </summary>
public sealed class AnalisesDevidasDaConvocacao(ConfiguracaoVigenteDoProcesso configuracoes, IPreenchimentoDaConvocacaoRepository preenchimentos,
    IEncaminhamentosDaConvocacaoRepository encaminhamentos, PassagemDoConvocadoPelosLugares passagem)
{
    // A versão publicada não muda: quem apura várias convocações da mesma chamada a lê uma vez.
    private readonly Dictionary<(Guid Processo, Guid Versao), ConfiguracaoVigente> _versoes = [];

    internal async Task<AnalisesDevidas> ApurarAsync(ConvocacaoView convocacao, CancellationToken cancellationToken)
    {
        ConfiguracaoVigente versao = await VersaoAsync(convocacao, cancellationToken).ConfigureAwait(false);
        string modalidade = convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo;
        LugarPendente[] pendentes = await PendentesAsync(versao.Configuracao, convocacao, modalidade, cancellationToken).ConfigureAwait(false);
        if (pendentes.Length == 0) return AnalisesDevidas.Nenhuma;

        IReadOnlyList<Ternario> passagens = Lido(await passagem.ApurarAsync(convocacao.ProcessoSeletivoId, versao.NumeroDaVersao,
            [.. pendentes.Select(static pendente => pendente.Lugar)], (convocacao.InscricaoId, modalidade), cancellationToken).ConfigureAwait(false), convocacao);
        LugarPendente[] daPessoa = [.. pendentes.Where((_, indice) => passagens[indice] == Ternario.Verdadeiro)];

        return new([.. daPessoa.SelectMany(static pendente => pendente.Devidas)], daPessoa.Sum(static pendente => pendente.SemBancaPrevista),
            passagens.Count(static passa => passa == Ternario.Indeterminado));
    }

    private async Task<ConfiguracaoVigente> VersaoAsync(ConvocacaoView convocacao, CancellationToken cancellationToken)
    {
        (Guid, Guid) chave = (convocacao.ProcessoSeletivoId, convocacao.VersaoConfiguracaoId);
        if (_versoes.TryGetValue(chave, out ConfiguracaoVigente? lida)) return lida;
        return _versoes[chave] = Lido(await configuracoes
            .LerDaVersaoAsync(convocacao.ProcessoSeletivoId, convocacao.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false), convocacao);
    }

    /// <summary>Os lugares da fase da chamada em que esta convocação já concluiu o envio e ainda tem análise a fazer.</summary>
    private async Task<LugarPendente[]> PendentesAsync(
        ConfiguracaoPublicada configuracao, ConvocacaoView convocacao, string modalidade, CancellationToken cancellationToken)
    {
        IReadOnlySet<CodigoDoFormulario> enviados = await EnviadosAsync(convocacao, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> encaminhadas = await encaminhamentos
            .ListarAnalisesJaEncaminhadasAsync(convocacao.Id, cancellationToken).ConfigureAwait(false);

        return [.. LugarQueRecebeConvocados.Da(FaseDaChamada.Na(configuracao, convocacao.FaseChave), configuracao)
            .Where(lugar => lugar.EnvioConcluido(enviados))
            .Select(lugar => Pendente(lugar, lugar.DaModalidade(modalidade), encaminhadas))
            .Where(static pendente => pendente.Devidas.Count > 0 || pendente.SemBancaPrevista > 0)];
    }

    private static LugarPendente Pendente(LugarQueRecebeConvocados lugar, AnalisesDaModalidade daPessoa, IReadOnlySet<Guid> encaminhadas) => new(lugar,
        [.. daPessoa.ComBanca.Where(analise => !encaminhadas.Contains(analise.PrimeiraBancaId))
            .Select(analise => new AnaliseDevida(lugar.FaseId, lugar.EtapaId, analise.PrimeiraBancaId, analise.Bancas))],
        daPessoa.SemBanca.Count);

    /// <summary>O envio feito para outra convocação não vale para esta, nem o rascunho.</summary>
    private async Task<IReadOnlySet<CodigoDoFormulario>> EnviadosAsync(ConvocacaoView convocacao, CancellationToken cancellationToken)
    {
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(convocacao.InscricaoId, cancellationToken).ConfigureAwait(false);
        return situacoes.Where(situacao => situacao.ConvocacaoId == convocacao.Id && situacao.Situacao == SituacaoDoPreenchimento.Enviado)
            .Select(static situacao => CodigoDoFormulario.Criar(situacao.FormularioCodigo).Value!).ToHashSet();
    }

    private static T Lido<T>(Result<T> resultado, ConvocacaoView convocacao) => resultado.IsSuccess
        ? resultado.Value!
        : throw new InvalidOperationException($"Não foi possível apurar as análises da convocação {convocacao.Id}: {resultado.Error!.Code}.");

    /// <summary>Um lugar e o que falta nele para a convocação, se ela passar por ali.</summary>
    private sealed record LugarPendente(LugarQueRecebeConvocados Lugar, IReadOnlyList<AnaliseDevida> Devidas, int SemBancaPrevista);
}
