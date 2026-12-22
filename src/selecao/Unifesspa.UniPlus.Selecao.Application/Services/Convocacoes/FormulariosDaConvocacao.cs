namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Os formulários obrigatórios da fase da chamada, na versão que ela fixou, cada um com o prazo de envio.</summary>
internal static class FormulariosDaConvocacao
{
    public static Result<ConvocacaoDaPessoa> De(ConvocacaoView convocacao, VersoesDoProcessoLidas versoes)
    {
        VersaoConfiguracao fixada = versoes.Fixada(convocacao.VersaoConfiguracaoId);
        Result<EnvelopeReidratado> lida = versoes.Ler(fixada);
        if (lida.IsFailure)
        {
            return Result<ConvocacaoDaPessoa>.Failure(lida.Error!);
        }

        Result<List<FormularioDaChamada>> formularios = ComPrazos(
            ObrigatoriosDaFase(lida.Value!.Configuracao, convocacao.FaseChave), convocacao, versoes, fixada);
        return formularios.IsFailure
            ? Result<ConvocacaoDaPessoa>.Failure(formularios.Error!)
            : Result<ConvocacaoDaPessoa>.Success(
                new ConvocacaoDaPessoa(convocacao, new VersaoDaChamada(fixada, lida.Value!), formularios.Value!));
    }

    private static Result<List<FormularioDaChamada>> ComPrazos(
        IEnumerable<FormularioProcesso> obrigatorios, ConvocacaoView convocacao, VersoesDoProcessoLidas versoes, VersaoConfiguracao fixada)
    {
        List<FormularioDaChamada> formularios = [];
        foreach (FormularioProcesso formulario in obrigatorios)
        {
            Result<JanelaDeTempo> prazo = Prazo(formulario, convocacao, versoes, fixada);
            if (prazo.IsFailure)
            {
                return Result<List<FormularioDaChamada>>.Failure(prazo.Error!);
            }

            formularios.Add(new FormularioDaChamada(formulario, prazo.Value!));
        }

        return Result<List<FormularioDaChamada>>.Success(formularios);
    }

    private static IEnumerable<FormularioProcesso> ObrigatoriosDaFase(ConfiguracaoPublicada configuracao, string faseChave)
    {
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(f => f.Chave.Valor == faseChave)
            ?? throw new InvalidOperationException($"A fase '{faseChave}' da chamada não está na versão que ela fixou.");

        return configuracao.Coleta.Formularios.Where(f => f.FaseId == fase.Id && f.Obrigatorio);
    }

    // As versões posteriores só são lidas quando há fim declarado: o fim herdado acompanha a chamada.
    private static Result<JanelaDeTempo> Prazo(
        FormularioProcesso formulario, ConvocacaoView convocacao, VersoesDoProcessoLidas versoes, VersaoConfiguracao fixada)
    {
        List<FimDeclaradoDepois> depois = [];
        foreach (VersaoConfiguracao versao in formulario.PrazoDeEnvio?.Fim is null ? [] : versoes.Posteriores(fixada))
        {
            Result<EnvelopeReidratado> lida = versoes.Ler(versao);
            if (lida.IsFailure)
            {
                return Result<JanelaDeTempo>.Failure(lida.Error!);
            }

            AcrescentarFim(depois, versao, lida.Value!.Configuracao.Coleta.FormularioDe(formulario.Codigo));
        }

        JanelaDeTempo chamada = new(convocacao.PeriodoDeEnvio.Inicio, convocacao.PeriodoDeEnvio.Fim);
        return Result<JanelaDeTempo>.Success(PrazoEfetivoDaConvocacao.Calcular(formulario, chamada, depois));
    }

    private static void AcrescentarFim(List<FimDeclaradoDepois> depois, VersaoConfiguracao versao, FormularioProcesso? formulario)
    {
        if (formulario?.PrazoDeEnvio?.Fim is { } fim)
        {
            depois.Add(new FimDeclaradoDepois(versao.VigenteAPartirDe, fim));
        }
    }
}
