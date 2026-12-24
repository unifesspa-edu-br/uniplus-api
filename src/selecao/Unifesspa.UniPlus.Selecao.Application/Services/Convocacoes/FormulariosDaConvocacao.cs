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
        Result<FormulariosDaChamada> daChamada = DaChamada(PedidoDaChamada.De(convocacao), versoes);
        return daChamada.IsFailure
            ? Result<ConvocacaoDaPessoa>.Failure(daChamada.Error!)
            : Result<ConvocacaoDaPessoa>.Success(new(convocacao, daChamada.Value!.Versao, daChamada.Value!.Formularios));
    }

    /// <summary>O que a chamada pede a todos os convocados dela.</summary>
    public static Result<FormulariosDaChamada> DaChamada(PedidoDaChamada chamada, VersoesDoProcessoLidas versoes)
    {
        VersaoConfiguracao fixada = versoes.Fixada(chamada.VersaoConfiguracaoId);
        Result<EnvelopeReidratado> lida = versoes.Ler(fixada);
        if (lida.IsFailure)
        {
            return Result<FormulariosDaChamada>.Failure(lida.Error!);
        }

        ConfiguracaoPublicada configuracao = lida.Value!.Configuracao;
        Result<List<FormularioDaChamada>> formularios = ComPrazos(
            configuracao.Coleta.ObrigatoriosDaFase(FaseDaChamada.Na(configuracao, chamada.FaseChave).Id), chamada, versoes, fixada);
        return formularios.IsFailure
            ? Result<FormulariosDaChamada>.Failure(formularios.Error!)
            : Result<FormulariosDaChamada>.Success(new(chamada, new VersaoDaChamada(fixada, lida.Value!), formularios.Value!));
    }

    private static Result<List<FormularioDaChamada>> ComPrazos(
        IEnumerable<FormularioProcesso> obrigatorios, PedidoDaChamada chamada, VersoesDoProcessoLidas versoes, VersaoConfiguracao fixada)
    {
        List<FormularioDaChamada> formularios = [];
        foreach (FormularioProcesso formulario in obrigatorios)
        {
            Result<JanelaDeTempo> prazo = Prazo(formulario, chamada, versoes, fixada);
            if (prazo.IsFailure)
            {
                return Result<List<FormularioDaChamada>>.Failure(prazo.Error!);
            }

            formularios.Add(new FormularioDaChamada(formulario, prazo.Value!));
        }

        return Result<List<FormularioDaChamada>>.Success(formularios);
    }

    // As versões posteriores só são lidas quando há fim declarado: o fim herdado acompanha a chamada.
    private static Result<JanelaDeTempo> Prazo(
        FormularioProcesso formulario, PedidoDaChamada chamada, VersoesDoProcessoLidas versoes, VersaoConfiguracao fixada)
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

        return Result<JanelaDeTempo>.Success(PrazoEfetivoDaConvocacao.Calcular(formulario, chamada.PeriodoDeEnvio, depois));
    }

    private static void AcrescentarFim(List<FimDeclaradoDepois> depois, VersaoConfiguracao versao, FormularioProcesso? formulario)
    {
        if (formulario?.PrazoDeEnvio?.Fim is { } fim)
        {
            depois.Add(new FimDeclaradoDepois(versao.VigenteAPartirDe, fim));
        }
    }
}
