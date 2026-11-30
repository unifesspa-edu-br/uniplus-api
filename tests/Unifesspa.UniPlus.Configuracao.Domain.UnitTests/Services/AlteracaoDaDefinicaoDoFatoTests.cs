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

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services.FatoDeTesteDaAlteracao;

/// <summary>
/// A alteração dos eixos do fato do administrador (ADR-0136, emenda de 17/10/2026): o subconjunto que
/// o cadastro de cada tipo aceita, as validações do cadastro acumuladas e a coerência com os valores.
/// </summary>
public sealed class AlteracaoDaDefinicaoDoFatoTests
{
    [Fact(DisplayName = "Fato declarado troca domínio, fonte, escopo, ponto de resolução e proteção")]
    public void Declarado_TrocaOsEixos()
    {
        FatoCandidato fato = DeclaradoComEixosTrocados();

        fato.Should().BeEquivalentTo(new
        {
            Dominio = TipoDoDado.Opcao,
            Cardinalidade = QuantidadeDeValores.VariosValores,
            FonteValores = FonteValoresFato.Catalogo,
            PontoResolucao = "HABILITACAO",
            Escopo = EscopoFato.MembroGrupo,
            ClassificacaoProtecao = ClassificacaoDeProtecao.Sensivel,
            FinalidadeTratamento = "Nova finalidade",
        });
    }

    [Fact(DisplayName = "Fato declarado mantém o código, a origem e o vínculo quando troca os eixos")]
    public void Declarado_TrocaOsEixos_MantemCodigoOrigemEVinculo() =>
        DeclaradoComEixosTrocados().Should().BeEquivalentTo(new
        {
            Codigo = "TEM_RENDA",
            Origem = OrigemFato.Declarado,
            Binding = "CAMPO_FORMULARIO:TEM_RENDA",
        });

    [Fact(DisplayName = "Derivado por regra troca o domínio e infere a cardinalidade e a fonte dele")]
    public void Derivado_TrocaODominio()
    {
        FatoCandidato fato = Derivado("PERFIL");

        Result resultado = fato.AlterarDefinicao(
            Definicao(TipoDoDado.Opcao, ponto: "HABILITACAO", escopo: EscopoFato.Candidato), Catalogo(fato));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        fato.Should().BeEquivalentTo(new
        {
            Dominio = TipoDoDado.Opcao,
            Cardinalidade = QuantidadeDeValores.VariosValores,
            FonteValores = FonteValoresFato.Catalogo,
            PontoResolucao = "HABILITACAO",
            Binding = "REGRA_DE_CALCULO:PERFIL",
        });
    }

    [Fact(DisplayName = "Agregado troca o ponto de resolução e a proteção")]
    public void Agregado_TrocaPontoEProtecao() =>
        AgregadoComPontoEProtecaoTrocados().Should().BeEquivalentTo(new
        {
            PontoResolucao = "HABILITACAO",
            ClassificacaoProtecao = ClassificacaoDeProtecao.Sensivel,
            Binding = "RESUMO_DE_GRUPO:CATEGORIA_RENDA_MEMBRO_FAMILIA",
        });

    [Fact(DisplayName = "Agregado mantém o domínio, a fonte e o escopo do membro quando troca o ponto e a proteção")]
    public void Agregado_TrocaPontoEProtecao_MantemEixosDoMembro() =>
        AgregadoComPontoEProtecaoTrocados().Should().BeEquivalentTo(new
        {
            Dominio = TipoDoDado.Opcao,
            Cardinalidade = QuantidadeDeValores.VariosValores,
            FonteValores = FonteValoresFato.Catalogo,
            Escopo = EscopoFato.Candidato,
        });

    [Theory(DisplayName = "Só dado de opção tem vários valores: a redefinição para os demais tipos é recusada no campo da cardinalidade")]
    [InlineData(TipoDoDado.Numerico, null)]
    [InlineData(TipoDoDado.SimOuNao, null)]
    [InlineData(TipoDoDado.Texto, FormatoTexto.Livre)]
    [InlineData(TipoDoDado.Data, null)]
    [InlineData(TipoDoDado.Endereco, null)]
    public void Declarado_VariosValoresForaDeOpcao_RecusaNaCardinalidade(TipoDoDado dominio, FormatoTexto? formato)
    {
        FatoCandidato fato = Declarado("TEM_RENDA");

        fato.AlterarDefinicao(Definicao(dominio, QuantidadeDeValores.VariosValores, formato: formato), Catalogo(fato))
            .Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
                ("cardinalidade", FatoCandidatoErrorCodes.VariosValoresForaDeOpcao));
        fato.Cardinalidade.Should().Be(QuantidadeDeValores.ValorUnico);
    }

    [Fact(DisplayName = "Dado de opção aceita vários valores na redefinição")]
    public void Declarado_OpcaoComVariosValores_Aceita()
    {
        FatoCandidato fato = Declarado("TEM_RENDA");

        fato.AlterarDefinicao(Definicao(TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, FonteValoresFato.Catalogo), Catalogo(fato))
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Fato de sistema recusa a alteração dos eixos")]
    public void Sistema_Recusa()
    {
        FatoCandidato sistema = CriacaoDoFato.Criar(
            new DescritivoDoFato("COR_RACA", "Cor ou raça", "Descrição do fato."),
            OrigemFato.Declarado,
            "CAMPO_FORMULARIO:COR_RACA",
            new DefinicaoDoFato(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresFato.Catalogo, null, "INSCRICAO", EscopoFato.Candidato, ClassificacaoDeProtecao.Sensivel, Finalidade, Hipotese),
            sistema: true).Value!;

        sistema.AlterarDefinicao(Definicao(TipoDoDado.SimOuNao), Catalogo(sistema))
            .Error!.Code.Should().Be(FatoCandidatoErrorCodes.DefinicaoDoFatoDeSistemaTravada);
    }

    [Fact(DisplayName = "As recusas do cadastro acumulam, cada uma no campo do eixo, e o fato fica como estava")]
    public void Declarado_RecusasDoCadastro_AcumulamESemMutar()
    {
        FatoCandidato fato = Declarado("TEM_RENDA");

        Result resultado = fato.AlterarDefinicao(DefinicaoComEixosIncoerentes(), Catalogo(fato));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("fonteValores", FatoCandidatoErrorCodes.FonteValoresForaDeCategorico),
            ("formato", FatoCandidatoErrorCodes.FormatoObrigatorio),
            ("classificacaoProtecao", FatoCandidatoErrorCodes.ClassificacaoAbaixoDoMinimoDoDominio),
        ]);
        fato.Should().BeEquivalentTo(new { Dominio = TipoDoDado.SimOuNao, FonteValores = (FonteValoresFato?)null, ClassificacaoProtecao = ClassificacaoDeProtecao.Pessoal });
    }

    [Fact(DisplayName = "Hipótese legal que não cabe na classificação e formato fora de texto são recusados")]
    public void Declarado_HipoteseEFormato_Recusa()
    {
        FatoCandidato fato = Declarado("TEM_RENDA");

        Result resultado = fato.AlterarDefinicao(
            DeDeclarado(TipoDoDado.SimOuNao, FormatoTexto.Cpf, ClassificacaoDeProtecao.Sensivel, HipoteseLegalTratamento.ExecucaoContrato),
            Catalogo(fato));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("formato", FatoCandidatoErrorCodes.FormatoForaDeTexto),
            ("hipoteseLegal", FatoCandidatoErrorCodes.HipoteseLegalIncompativelComClassificacao),
        ]);
    }

    [Fact(DisplayName = "Derivado por regra de domínio texto é recusado no domínio")]
    public void Derivado_Texto_Recusa()
    {
        FatoCandidato fato = Derivado("PERFIL");

        fato.AlterarDefinicao(Definicao(TipoDoDado.Texto, classificacao: ClassificacaoDeProtecao.Pessoal), Catalogo(fato))
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "dominio",
                Error = new { Code = FatoCandidatoErrorCodes.DerivadoPorRegraSoBooleanoOuCategorico },
            });
    }

    [Fact(DisplayName = "O eixo que o tipo do fato infere não se informa")]
    public void EixoInferido_Informado_Recusa()
    {
        FatoCandidato derivado = Derivado("PERFIL");
        FatoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA");
        FatoCandidato agregado = Agregado("CATEGORIAS_RENDA", membro);

        derivado.AlterarDefinicao(Definicao(TipoDoDado.SimOuNao, cardinalidade: QuantidadeDeValores.VariosValores), Catalogo(derivado))
            .Errors.Should().ContainSingle().Which.Field.Should().Be("cardinalidade");
        agregado.AlterarDefinicao(Definicao(TipoDoDado.Opcao, escopo: EscopoFato.MembroGrupo), Catalogo(membro, agregado))
            .Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
            [
                ("dominio", FatoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoFato),
                ("escopo", FatoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoFato),
            ]);
    }

    [Fact(DisplayName = "Domínio que não comporta os valores cadastrados é recusado no campo do eixo")]
    public void Declarado_ComValores_RecusaDominioQueNaoOsComporta()
    {
        FatoCandidato fato = DeclaradoComValorDesativado();

        fato.AlterarDefinicao(DeDeclarado(TipoDoDado.SimOuNao), Catalogo(fato))
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "dominio",
                Error = new { Code = FatoCandidatoErrorCodes.DominioNaoComportaOsValores },
            }, "o valor desativado continua no fato, porque o código nunca é removido");
    }

    [Fact(DisplayName = "Fonte que não comporta os valores cadastrados é recusada no campo do eixo")]
    public void Declarado_ComValores_RecusaFonteQueNaoOsComporta()
    {
        FatoCandidato fato = DeclaradoComValorDesativado();

        fato.AlterarDefinicao(Definicao(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresFato.OpcoesDoProcesso), Catalogo(fato))
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "fonteValores",
                Error = new { Code = FatoCandidatoErrorCodes.FonteNaoComportaOsValores },
            });
    }

    [Fact(DisplayName = "Domínio que deixa de valer as regras padrão do derivado é recusado no domínio")]
    public void Derivado_RegrasPadrao_RecusaDominioQueDeixaDeValer()
    {
        FatoCandidato renda = Declarado("TEM_RENDA");
        FatoCandidato derivado = Derivado("PERFIL");
        derivado.DefinirRegrasPadrao([Booleana(("TEM_RENDA", true))], Catalogo(renda, derivado)).IsSuccess.Should().BeTrue();

        Result resultado = derivado.AlterarDefinicao(Definicao(TipoDoDado.Opcao), Catalogo(renda, derivado));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("dominio");
        derivado.Dominio.Should().Be(TipoDoDado.SimOuNao);
    }

    private static FatoCandidato DeclaradoComEixosTrocados()
    {
        FatoCandidato fato = Declarado("TEM_RENDA");

        Result resultado = fato.AlterarDefinicao(
            Definicao(TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, FonteValoresFato.Catalogo, ponto: "HABILITACAO",
                escopo: EscopoFato.MembroGrupo, classificacao: ClassificacaoDeProtecao.Sensivel, finalidade: " Nova finalidade "),
            Catalogo(fato));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return fato;
    }

    private static FatoCandidato AgregadoComPontoEProtecaoTrocados()
    {
        FatoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA");
        FatoCandidato agregado = Agregado("CATEGORIAS_RENDA", membro);

        Result resultado = agregado.AlterarDefinicao(
            Definicao(dominio: null, ponto: "HABILITACAO", classificacao: ClassificacaoDeProtecao.Sensivel, escopo: null), Catalogo(membro, agregado));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return agregado;
    }

    private static DefinicaoDoFato DefinicaoComEixosIncoerentes() =>
        new(
            TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, FonteValoresFato.Catalogo, null, "INSCRICAO", EscopoFato.Candidato,
            ClassificacaoDeProtecao.Publico, Finalidade, HipoteseLegalTratamento.Consentimento);

    private static FatoCandidato DeclaradoComValorDesativado()
    {
        FatoCandidato fato = Declarado("TIPO_RENDA", TipoDoDado.Opcao, FonteValoresFato.Catalogo);
        fato.AdicionarValorDominio("RURAL", "Rural", 0, ativo: true).IsSuccess.Should().BeTrue();
        fato.DesativarValor("RURAL").IsSuccess.Should().BeTrue();
        return fato;
    }
}
