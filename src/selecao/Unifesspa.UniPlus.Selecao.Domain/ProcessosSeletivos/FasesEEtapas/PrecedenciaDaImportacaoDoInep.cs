namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class PrecedenciaDaImportacaoDoInep
{
    internal static Veredicto Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, IReadOnlyList<OpcaoDoDado> opcoes)
    {
        EtapaDeclarada[] notas = [.. etapas.Etapas.Where(static etapa => etapa.NotaVemDoEnem)];
        FaseOuEtapaCitada[] partes = [.. ExigenciaDaHomologacaoPorOrigem.FasesRecusadasQueImpedemConhecerHomologacao(cronograma), .. etapas.EtapasRecusadasPelaLeitura];
        if (partes.Length > 0) return Veredicto.SemJulgarPor(partes);
        if (notas.Length == 0 || !cronograma.Fases.Any(static fase => fase.Atos.RegraDeHomologacao?.TemConfirmacaoDoInep == true)) return Veredicto.Atendido;
        FaseDeclarada[] importadoras = [.. notas.Select(etapa => BancaDaConsultaDoInep.FaseDaBancaResolvida(etapa, cronograma)).OfType<FaseDeclarada>()];
        bool incompleta = importadoras.Length != notas.Length;
        FieldError[] causas = [.. cronograma.Fases.SelectMany((fase, posicao) => Causas(fase, posicao, incompleta ? null : importadoras, opcoes))];
        return new Veredicto(causas, [], incompleta);
    }

    private static IEnumerable<FieldError> Causas(FaseDeclarada fase, int posicao, FaseDeclarada[]? importadoras, IReadOnlyList<OpcaoDoDado> opcoes) =>
        !ExigenciaDaHomologacaoPorOrigem.HomologaAsInscricoes(fase) ? [] : fase.Atos.RegraDeHomologacao!.CondicoesDoInep()
            .Select(par => Causa(fase, new(posicao, par.Alternativa, par.Posicao), par.Condicao.EdicaoDoExame, importadoras, opcoes))
            .OfType<FieldError>();

    private static FieldError? Causa(FaseDeclarada fase, PosicaoDaCondicao posicao, int edicao, FaseDeclarada[]? importadoras, IReadOnlyList<OpcaoDoDado> opcoes)
    {
        bool declarada = EdicoesDoExameDaHomologacao.EdicoesDeclaradas(opcoes).Contains(edicao.ToString(CultureInfo.InvariantCulture));
        string? mensagem = !declarada || importadoras is null ? null
            : importadoras.All(importadora => importadora.Janela.Fim is { } fim && fase.Janela.Inicio is { } inicio && fim < inicio) ? null
            : $"A fase que importa as notas do INEP precisa terminar antes do início da fase {fase.Citacao}. Ajuste o período de uma das duas fases.";
        return mensagem is null ? null : CronogramaDoProcesso.NaFase(posicao.Fase,
            $"regraDeHomologacao.alternativas[{posicao.Alternativa}].condicoes[{posicao.Condicao}]",
            new DomainError(HomologacaoDasInscricoesErrorCodes.FaseDeImportacaoDoInepNaoAnterior, mensagem));
    }
    private readonly record struct PosicaoDaCondicao(int Fase, int Alternativa, int Condicao);
}
