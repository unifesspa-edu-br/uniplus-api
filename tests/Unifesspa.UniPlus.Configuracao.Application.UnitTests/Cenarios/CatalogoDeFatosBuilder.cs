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
/// Monta um catálogo de fatos pelas fábricas do produto: cada montagem gera fatos novos, com os
/// identificadores que o produto atribui. O catálogo tem o certificado, a renda, a opção feita, a
/// opção pelas cotas da lei, a categoria de renda (membro de grupo), o perfil derivado da renda e o
/// agregado das categorias de renda.
/// </summary>
internal sealed class CatalogoDeFatosBuilder
{
    public const string Finalidade = "Enquadramento na reserva de vagas.";
    public const HipoteseLegalTratamento Hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;

    private readonly List<(string Codigo, FonteValoresFato Fonte)> _fatosDeOpcao = [];
    private readonly List<(string Antecessora, string Sucessora)> _precedencias = [];
    private string _pontoDoMembro = "INSCRICAO";

    public CatalogoDeFatosBuilder ComMembroDeCategoriaResolvidoEm(string ponto)
    {
        _pontoDoMembro = ponto;
        return this;
    }

    public CatalogoDeFatosBuilder ComPrecedencia(string antecessora, string sucessora)
    {
        _precedencias.Add((antecessora, sucessora));
        return this;
    }

    public CatalogoDeFatosBuilder ComFatoDeOpcao(string codigo, FonteValoresFato fonte)
    {
        _fatosDeOpcao.Add((codigo, fonte));
        return this;
    }

    public CatalogoDeFatos Construir()
    {
        FatoCandidato renda = Declarado("RENDA");
        FatoCandidato membro = Declarado("CATEGORIA_RENDA_MEMBRO_FAMILIA", TipoDoDado.Opcao, FonteValoresFato.Catalogo, EscopoFato.MembroGrupo, _pontoDoMembro);
        List<FatoCandidato> fatos =
        [
            Declarado("CERTIFICADO"), renda, Declarado("OPTOU"), Declarado(OpcaoPelasCotasDaLei.Fato), membro,
            PerfilDerivadoDe(renda), AgregadoDeCategoriasDe(membro), .. _fatosDeOpcao.Select(f => Declarado(f.Codigo, TipoDoDado.Opcao, f.Fonte)),
        ];
        PrecedenciaFase[] precedencias =
            [.. _precedencias.Select(p => Conferido(PrecedenciaFase.Criar(p.Antecessora, p.Sucessora, permiteSobreposicao: false, [])))];

        return new CatalogoDeFatos(fatos, precedencias);
    }

    /// <summary>A definição de um fato do administrador, com a proteção de dados dos cenários.</summary>
    public static DefinicaoDoFato Definicao(
        TipoDoDado? dominio,
        FonteValoresFato? fonte = null,
        string ponto = "INSCRICAO",
        EscopoFato? escopo = EscopoFato.Candidato,
        string finalidade = Finalidade) =>
        new(dominio, dominio is null ? null : QuantidadeDeValores.ValorUnico, fonte, null, ponto, escopo, ClassificacaoDeProtecao.Pessoal, finalidade, Hipotese);

    public static FatoCandidato Declarado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        FonteValoresFato? fonte = null,
        EscopoFato escopo = EscopoFato.Candidato,
        string ponto = "INSCRICAO") =>
        Conferido(CriacaoDoFato.CriarDoAdministrador(
            new DescritivoDoFato(codigo, codigo, "Descrição do fato."), Definicao(dominio, fonte, ponto, escopo)));

    private static FatoCandidato PerfilDerivadoDe(FatoCandidato renda)
    {
        FatoCandidato perfil = Conferido(CriacaoDoFato.CriarDerivadoDoAdministrador(
            new DescritivoDoFato("PERFIL", "PERFIL", "Descrição do fato."), Definicao(TipoDoDado.SimOuNao, escopo: EscopoFato.Candidato)));
        Conferido(perfil.DefinirRegrasPadrao([RegraBooleana("RENDA")], new CatalogoDeFatos([renda, perfil], [])));
        return perfil;
    }

    private static FatoCandidato AgregadoDeCategoriasDe(FatoCandidato membro) =>
        Conferido(CriacaoDoFato.CriarAgregadoDoAdministrador(
            new DescritivoDoFato("CATEGORIAS_RENDA", "CATEGORIAS_RENDA", "Descrição do fato."),
            "CATEGORIA_RENDA_MEMBRO_FAMILIA",
            new CatalogoDeFatos([membro], []),
            new DefinicaoDoFato(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)));

    private static RegraDerivacao RegraBooleana(string fato) =>
        RegraDerivacao.CriarBooleana(PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, Conferido(CondicaoDnf.Criar(fato, Operador.Igual, JsonSerializer.SerializeToElement(true))))]).Value!);

    private static T Conferido<T>(Result<T> resultado)
    {
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static void Conferido(Result resultado) =>
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
}
