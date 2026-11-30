namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Dados, definições e catálogos comuns aos testes da alteração da definição do dado.</summary>
internal static class DadoDeTesteDaAlteracao
{
    internal const string Finalidade = "Enquadramento na reserva de vagas.";
    internal const HipoteseLegalTratamento Hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;
    internal static readonly PrecedenciaFase[] InscricaoAntesDeHabilitacao =
        [PrecedenciaFase.Criar("INSCRICAO", "HABILITACAO", permiteSobreposicao: false, []).Value!];

    // O derivado resolve em HABILITACAO, antes de A (RESULTADO_FINAL, recusa já existente); a segunda
    // regra cita B, que só é conhecido em HABILITACAO.
    internal static (DadoCandidato Derivado, CatalogoDeDados Catalogo) DerivadoComDuasRegras(bool segundaRegra = true)
    {
        DadoCandidato a = Declarado("DADO_A");
        DadoCandidato b = Declarado("DADO_B", ponto: "HABILITACAO");
        DadoCandidato derivado = Derivado("PERFIL", ponto: "HABILITACAO");
        RegraDerivacao[] regras = segundaRegra ? [Booleana(("DADO_A", true)), Booleana(("DADO_B", true))] : [Booleana(("DADO_A", true))];
        derivado.DefinirRegrasPadrao(regras, Catalogo(a, b, derivado)).IsSuccess.Should().BeTrue();
        a.AlterarDefinicao(DeDeclarado(TipoDoDado.SimOuNao, ponto: "RESULTADO_FINAL"), Catalogo(a, b, derivado)).IsSuccess.Should().BeTrue();
        PrecedenciaFase[] precedencias =
        [
            PrecedenciaFase.Criar("INSCRICAO", "HABILITACAO", permiteSobreposicao: false, []).Value!,
            PrecedenciaFase.Criar("HABILITACAO", "RESULTADO_FINAL", permiteSobreposicao: false, []).Value!,
        ];
        return (derivado, new CatalogoDeDados([a, b, derivado], precedencias));
    }

    internal static DefinicaoDoDado Definicao(
        TipoDoDado? dominio = TipoDoDado.SimOuNao,
        QuantidadeDeValores? cardinalidade = null,
        FonteValoresDado? fonte = null,
        FormatoTexto? formato = null,
        string ponto = "INSCRICAO",
        EscopoDado? escopo = EscopoDado.Candidato,
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal,
        string finalidade = Finalidade,
        HipoteseLegalTratamento hipotese = Hipotese) =>
        new(dominio, cardinalidade, fonte, formato, ponto, escopo, classificacao, finalidade, hipotese);

    // O declarado informa a cardinalidade; o derivado e o agregado a inferem.
    internal static DefinicaoDoDado DeDeclarado(
        TipoDoDado dominio,
        FormatoTexto? formato = null,
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal,
        HipoteseLegalTratamento hipotese = Hipotese,
        string ponto = "INSCRICAO") =>
        Definicao(dominio, QuantidadeDeValores.ValorUnico, formato: formato, ponto: ponto, classificacao: classificacao, hipotese: hipotese);

    internal static DadoCandidato Declarado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        FonteValoresDado? fonte = null,
        string ponto = "INSCRICAO",
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, fonte, null, ponto, EscopoDado.Candidato, classificacao, Finalidade, Hipotese)).Value!;

    internal static DadoCandidato DeMembro(
        string codigo,
        TipoDoDado dominio = TipoDoDado.Opcao,
        FonteValoresDado fonte = FonteValoresDado.Catalogo,
        string ponto = "INSCRICAO",
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, dominio == TipoDoDado.Opcao ? fonte : null, null, ponto, EscopoDado.MembroGrupo, classificacao, Finalidade, Hipotese)).Value!;

    internal static DadoCandidato Agregado(
        string codigo,
        DadoCandidato membro,
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal,
        string ponto = "INSCRICAO",
        PrecedenciaFase[]? precedencias = null) =>
        CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            membro.Codigo,
            new CatalogoDeDados([membro], precedencias ?? []),
            new DefinicaoDoDado(null, null, null, null, ponto, null, classificacao, Finalidade, Hipotese)).Value!;

    internal static DadoCandidato Derivado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        string ponto = "INSCRICAO",
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal) =>
        CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, null, null, null, ponto, EscopoDado.Candidato, classificacao, Finalidade, Hipotese)).Value!;

    internal static CatalogoDeDados Catalogo(params DadoCandidato[] dados) => new(dados, []);

    internal static RegraDerivacao Booleana(params (string Dado, object Valor)[] condicoes) =>
        RegraDerivacao.CriarBooleana(Quando(condicoes));

    internal static PredicadoDnf Quando(params (string Dado, object Valor)[] condicoes) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas(
            [.. condicoes.Select(static c => (0, CondicaoDnf.Criar(c.Dado, Operador.Igual, JsonSerializer.SerializeToElement(c.Valor)).Value!))]).Value!;
}
