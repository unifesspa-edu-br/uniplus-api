namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;

using static Unifesspa.UniPlus.Configuracao.Domain.Entities.ConferenciaDaDefinicaoDoDado;

/// <summary>
/// As conferências do dado novo, na ordem do cadastro: código, apresentação, eixos de valor, ponto de
/// resolução, vínculo, escopo e proteção de dados. As violações independentes acumulam (ADR-0125); a que depende de
/// outro campo só é conferida quando esse campo é válido. Não grava nada: devolve o dado montado ou as recusas.
/// </summary>
internal sealed class ConferenciaDoNovoDado(
    DescritivoDoDado descritivo, OrigemDado origem, string binding, DefinicaoDoDado definicao, bool sistema)
{
    // O dado do administrador não tem código que calcule ou traga o valor: é declarado, ou calculado
    // pela regra que ele mesmo cadastra. Atributo do candidato, classificação e integração só existem
    // em dado de sistema.
    private static readonly FieldError VinculoExclusivoDeSistemaRecusado = new(
        "origem",
        new DomainError(
            DadoCandidatoErrorCodes.VinculoExclusivoDeDadoDeSistema,
            "Dado do administrador é declarado ou calculado por regra; atributo do candidato, classificação e integração só existem em dado de sistema."));

    private readonly List<FieldError> _erros = [];

    internal Result<DadoCandidato> Conferir()
    {
        Result<CodigoDadoCandidato> codigo = ConferirCodigo();
        Result<(string Nome, string Descricao, ComponenteDeExibicao? Componente)> apresentacao = ConferirApresentacao();
        ConferirEixosDeValor(_erros, definicao.Dominio, definicao.Cardinalidade, definicao.FonteValores, definicao.Formato);
        Result<string> ponto = ConferirPontoDeResolucao();
        string? vinculo = codigo.IsSuccess ? ConferirVinculo(codigo.Value!.Valor) : null;
        ConferirEscopo(_erros, definicao.Escopo);
        Result<ProtecaoDeDados> protecao = ConferirProtecao();

        return _erros.Count > 0
            ? Result<DadoCandidato>.ValidationFailure(_erros)
            : Result<DadoCandidato>.Success(Montar(codigo.Value!.Valor, apresentacao.Value, ponto.Value!, vinculo!, protecao.Value));
    }

    private Result<(string Nome, string Descricao, ComponenteDeExibicao? Componente)> ConferirApresentacao()
    {
        Result<(string Nome, string Descricao, ComponenteDeExibicao? Componente)> apresentacao = ValidarDescritivo(
            descritivo.Nome, descritivo.Descricao, descritivo.ComponenteExibicao);
        _erros.AddRange(apresentacao.Errors);
        return apresentacao;
    }

    private Result<string> ConferirPontoDeResolucao()
    {
        Result<string> ponto = ValidarPontoResolucao(definicao.PontoResolucao);
        _erros.AddRange(Presentes(ponto.IsFailure ? new FieldError("pontoResolucao", ponto.Error!) : null));
        return ponto;
    }

    private Result<ProtecaoDeDados> ConferirProtecao()
    {
        Result<ProtecaoDeDados> protecao = ValidarProtecao(
            definicao.Dominio.Valor, definicao.ClassificacaoProtecao, definicao.FinalidadeTratamento, definicao.HipoteseLegal);
        _erros.AddRange(protecao.Errors);
        return protecao;
    }

    private Result<CodigoDadoCandidato> ConferirCodigo()
    {
        Result<CodigoDadoCandidato> codigo = CodigoDadoCandidato.Criar(descritivo.Codigo);
        _erros.AddRange(Presentes(codigo.IsFailure ? new FieldError("codigo", codigo.Error!) : null));
        return codigo;
    }

    private string? ConferirVinculo(string codigo)
    {
        Result<string> resultado = ValidarBinding(binding, origem, codigo);
        if (resultado.IsFailure)
        {
            _erros.Add(new("binding", resultado.Error!));
        }
        else if (!sistema && VinculoExclusivoDeDadoDeSistema(resultado.Value!))
        {
            _erros.Add(VinculoExclusivoDeSistemaRecusado);
        }

        return resultado.Value;
    }

    private bool VinculoExclusivoDeDadoDeSistema(string vinculo) =>
        origem == OrigemDado.Integracao
        || VinculoDeDado.Usa(vinculo, MecanismoDoVinculo.AtributoCandidato)
        || VinculoDeDado.Usa(vinculo, MecanismoDoVinculo.Classificacao);

    private DadoCandidato Montar(
        string codigo,
        (string Nome, string Descricao, ComponenteDeExibicao? Componente) apresentacao,
        string ponto,
        string vinculo,
        ProtecaoDeDados protecao) =>
        new(
            new DescritivoDoDado(codigo, apresentacao.Nome, apresentacao.Descricao, apresentacao.Componente),
            origem,
            vinculo,
            new EixosDaDefinicao(
                definicao.Dominio.Valor!.Value, definicao.Cardinalidade.Valor!.Value, definicao.FonteValores.Valor, definicao.Formato.Valor, ponto,
                definicao.Escopo.Valor, protecao.Classificacao, protecao.Finalidade, protecao.Hipotese),
            sistema);
}
