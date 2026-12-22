namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Domain.Entities;
using Domain.ProcessosSeletivos.Formularios;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>O resultado da avaliação de um formulário de convocação e o contexto em que ela se fez.</summary>
internal sealed record AvaliacaoDaConvocacao(ContextoDaVersaoFixada Contexto, ResultadoDaAvaliacaoDaInscricao Resultado);

/// <summary>
/// Avalia o formulário de uma convocação na versão fixada pela chamada: a modalidade é a da convocação, as respostas já
/// enviadas na inscrição e nas fases anteriores são dados conhecidos, e só as deste formulário estão em preenchimento.
/// </summary>
internal static class AvaliacaoDoFormularioDaConvocacao
{
    public static Result<AvaliacaoDaConvocacao> Avaliar(
        FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento)
    {
        Result<ContextoDaVersaoFixada> contexto = ContextoDaVersaoFixadaResolver.ParaAsOpcoes(
            pedido.Convocacao.Versao.Lida, pedido.Convocacao.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId, null, [pedido.Pedido.Formulario]);
        if (contexto.IsFailure)
        {
            return Result<AvaliacaoDaConvocacao>.Failure(contexto.Error!);
        }

        Result<ResultadoDaAvaliacaoDaInscricao> resultado = AvaliacaoDaInscricaoPorOpcao.Avaliar(
            contexto.Value!, Entrada(contexto.Value!, pedido, preenchimento));
        return resultado.IsFailure
            ? Result<AvaliacaoDaConvocacao>.Failure(resultado.Error!)
            : Result<AvaliacaoDaConvocacao>.Success(new AvaliacaoDaConvocacao(contexto.Value!, resultado.Value!));
    }

    private static EntradaDaAvaliacaoDaInscricao Entrada(
        ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento)
    {
        FormularioDaInscricao enviado = pedido.Inscricao.Formulario;
        return EntradaDaAvaliacaoDaInscricao.Montar(
            DerivadosDoSistemaInscricao.ComOsDerivados(Somados(enviado.DefinicoesDasRespostas, contexto.Admitidas.Definicoes)),
            new(Somados(enviado.Preenchimento.Respostas, preenchimento.Respostas),
                Somados(
                    CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(enviado.Preenchimento.Grupos), enviado.Preenchimento),
                    preenchimento.Grupos),
                Conhecidos(contexto, pedido),
                PaginasJaEnviadas(contexto.Configuracao, pedido),
                Envio: null,
                EntradaDaAvaliacaoDaInscricao.SemApresentacoes));
    }

    private static Dictionary<string, T> Somados<T>(IReadOnlyDictionary<string, T> anteriores, IReadOnlyDictionary<string, T> destes)
    {
        Dictionary<string, T> somados = new(anteriores, StringComparer.Ordinal);
        foreach ((string codigo, T valor) in destes)
        {
            somados[codigo] = valor;
        }

        return somados;
    }

    private static Dictionary<string, DadoResolvido> Conhecidos(ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido)
    {
        Dictionary<string, DadoResolvido> conhecidos = new(
            DerivadosDoSistemaInscricao.DaInscricaoEnviada(pedido.Inscricao.Formulario, contexto.DatasDeReferenciaDosDados,
                DerivadosDoSistema.Dependencias.Keys.ToHashSet(StringComparer.Ordinal)),
            StringComparer.Ordinal);
        conhecidos[AvaliacaoDaInscricao.DadoDaModalidadeDaConvocacao] = DadoResolvido.Resolvido(
            JsonSerializer.SerializeToElement(pedido.Convocacao.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo));
        return conhecidos;
    }

    // As páginas dos formulários que já foram enviados contam como concluídas: pergunta facultativa deixada em branco
    // neles não fica pendente agora.
    private static HashSet<string> PaginasJaEnviadas(ConfiguracaoAvaliavel configuracao, FormularioDeUmaConvocacao pedido)
    {
        FormularioProcesso formulario = pedido.Pedido.Formulario;
        FaseCronograma fase = configuracao.Fases.Single(f => f.Id == formulario.FaseId);
        IReadOnlyList<FormularioDeclarado> fontes = AlcanceDasRespostas.Fontes(new PontoDeUso(fase, formulario.Declarado),
            configuracao.Formularios.Select(static f => f.Declarado), configuracao.Fases);
        return configuracao.Formularios
            .Where(f => f.Codigo != formulario.Codigo && fontes.Any(fonte => fonte.Codigo == f.Codigo))
            .SelectMany(static f => f.Paginas).Select(static p => p.Codigo).ToHashSet(StringComparer.Ordinal);
    }
}
