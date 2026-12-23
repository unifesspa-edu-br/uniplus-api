namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

/// <summary>
/// Os demais formulários que alcançam o formulário pedido (ADR-0171), o que a pessoa guardou neles em convocações e as
/// definições das respostas deles na versão fixada na chamada. O que foi respondido na inscrição vem com a própria inscrição.
/// </summary>
internal sealed record RespostasDosFormulariosAnteriores(
    IReadOnlyList<FormularioProcesso> Formularios,
    PreenchimentoDoCandidato Guardado,
    IReadOnlyDictionary<string, DefinicaoDaResposta> Definicoes)
{
    public static async Task<RespostasDosFormulariosAnteriores> LerAsync(
        FormularioDeUmaConvocacao pedido, IPreenchimentoDaConvocacaoRepository preenchimentos, CancellationToken cancellationToken)
    {
        ConfiguracaoPublicada configuracao = pedido.Convocacao.Versao.Lida.Configuracao;
        List<FormularioProcesso> formularios = QueAlcancam(configuracao, pedido.Pedido.Formulario);
        PreenchimentoDoCandidato guardado = await preenchimentos.ObterConteudoAsync(pedido.Inscricao.Id,
            [.. formularios.Select(static f => f.Codigo.Valor)], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        return new(formularios, guardado, ContextoDaVersaoFixadaResolver.Admitidas(configuracao, formularios).Definicoes);
    }

    private static List<FormularioProcesso> QueAlcancam(ConfiguracaoPublicada configuracao, FormularioProcesso pedido)
    {
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyList<FormularioDeclarado> fontes = AlcanceDasRespostas.Fontes(
            new PontoDeUso(fases.Single(f => f.Id == pedido.FaseId), pedido.Declarado),
            configuracao.Coleta.FormulariosDeclarados, fases);
        return [.. configuracao.Coleta.Formularios.Where(f => f.Codigo != pedido.Codigo && fontes.Any(fonte => fonte.Codigo == f.Codigo))];
    }
}
