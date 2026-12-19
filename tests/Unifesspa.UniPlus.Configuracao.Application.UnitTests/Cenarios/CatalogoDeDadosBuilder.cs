namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Monta um catálogo de dados pelas fábricas do produto: cada montagem gera dados novos, com os
/// identificadores que o produto atribui. O catálogo tem o certificado, a renda, a opção feita, a
/// opção pelas cotas da lei, a categoria de renda (membro de grupo), o perfil derivado da renda e o
/// agregado das categorias de renda.
/// </summary>
internal sealed class CatalogoDeDadosBuilder
{
    public const string Finalidade = "Enquadramento na reserva de vagas.";
    public const HipoteseLegalTratamento Hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;

    private readonly List<(string Codigo, FonteValoresDado Fonte)> _dadosDeOpcao = [];
    private readonly List<(string Antecessora, string Sucessora)> _precedencias = [];
    private string _pontoDoMembro = "INSCRICAO";

    public CatalogoDeDadosBuilder ComMembroDeCategoriaResolvidoEm(string ponto)
    {
        _pontoDoMembro = ponto;
        return this;
    }

    public CatalogoDeDadosBuilder ComPrecedencia(string antecessora, string sucessora)
    {
        _precedencias.Add((antecessora, sucessora));
        return this;
    }

    public CatalogoDeDadosBuilder ComDadoDeOpcao(string codigo, FonteValoresDado fonte)
    {
        _dadosDeOpcao.Add((codigo, fonte));
        return this;
    }

    public CatalogoDeDados Construir()
    {
        DadoCandidato renda = Declarado("RENDA");
        DadoCandidato membro = Declarado("CATEGORIA_RENDA_MEMBRO_FAMILIA", TipoDoDado.Opcao, FonteValoresDado.Catalogo, EscopoDado.MembroGrupo, _pontoDoMembro);
        List<DadoCandidato> dados =
        [
            Declarado("CERTIFICADO"), renda, Declarado("OPTOU"), Declarado("INDIGENA"), Declarado("CONCORRER_PPI"), Declarado(OpcaoPelasCotasDaLei.Dado), membro,
            PerfilDerivadoDe(renda), AgregadoDeCategoriasDe(membro), .. _dadosDeOpcao.Select(f => Declarado(f.Codigo, TipoDoDado.Opcao, f.Fonte)),
        ];
        PrecedenciaFase[] precedencias =
            [.. _precedencias.Select(p => Conferido(PrecedenciaFase.Criar(p.Antecessora, p.Sucessora, permiteSobreposicao: false, [])))];

        return new CatalogoDeDados(dados, precedencias);
    }

    /// <summary>A definição de um dado do administrador, com a proteção de dados dos cenários.</summary>
    public static DefinicaoDoDado Definicao(
        TipoDoDado? dominio,
        FonteValoresDado? fonte = null,
        string ponto = "INSCRICAO",
        EscopoDado? escopo = EscopoDado.Candidato,
        string finalidade = Finalidade) =>
        new(dominio, dominio is null ? null : QuantidadeDeValores.ValorUnico, fonte, null, ponto, escopo, ClassificacaoDeProtecao.Pessoal, finalidade, Hipotese);

    public static DadoCandidato Declarado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        FonteValoresDado? fonte = null,
        EscopoDado escopo = EscopoDado.Candidato,
        string ponto = "INSCRICAO") =>
        Conferido(CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."), Definicao(dominio, fonte, ponto, escopo)));

    private static DadoCandidato PerfilDerivadoDe(DadoCandidato renda)
    {
        DadoCandidato perfil = Conferido(CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado("PERFIL", "PERFIL", "Descrição do dado."), Definicao(TipoDoDado.SimOuNao, escopo: EscopoDado.Candidato)));
        Conferido(perfil.DefinirRegrasPadrao([RegraBooleana("RENDA")], new CatalogoDeDados([renda, perfil], [])));
        return perfil;
    }

    private static DadoCandidato AgregadoDeCategoriasDe(DadoCandidato membro) =>
        Conferido(CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("CATEGORIAS_RENDA", "CATEGORIAS_RENDA", "Descrição do dado."),
            "CATEGORIA_RENDA_MEMBRO_FAMILIA",
            new CatalogoDeDados([membro], []),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)));

    private static RegraDerivacao RegraBooleana(string dado) =>
        RegraDerivacao.CriarBooleana(PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, Conferido(CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true))))]).Value!);

    private static T Conferido<T>(Result<T> resultado)
    {
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static void Conferido(Result resultado) =>
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
}
