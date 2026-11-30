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

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services.DadoDeTesteDaAlteracao;

/// <summary>
/// A alteração dos eixos do dado do administrador (ADR-0136, emenda de 17/10/2026): o subconjunto que
/// o cadastro de cada tipo aceita, as validações do cadastro acumuladas e a coerência com os valores.
/// </summary>
public sealed class AlteracaoDaDefinicaoDoDadoTests
{
    [Fact(DisplayName = "Dado declarado troca domínio, fonte, escopo, ponto de resolução e proteção")]
    public void Declarado_TrocaOsEixos()
    {
        DadoCandidato dado = DeclaradoComEixosTrocados();

        dado.Should().BeEquivalentTo(new
        {
            Dominio = TipoDoDado.Opcao,
            Cardinalidade = QuantidadeDeValores.VariosValores,
            FonteValores = FonteValoresDado.Catalogo,
            PontoResolucao = "HABILITACAO",
            Escopo = EscopoDado.MembroGrupo,
            ClassificacaoProtecao = ClassificacaoDeProtecao.Sensivel,
            FinalidadeTratamento = "Nova finalidade",
        });
    }

    [Fact(DisplayName = "Dado declarado mantém o código, a origem e o vínculo quando troca os eixos")]
    public void Declarado_TrocaOsEixos_MantemCodigoOrigemEVinculo() =>
        DeclaradoComEixosTrocados().Should().BeEquivalentTo(new
        {
            Codigo = "TEM_RENDA",
            Origem = OrigemDado.Declarado,
            Binding = "CAMPO_FORMULARIO:TEM_RENDA",
        });

    [Fact(DisplayName = "Derivado por regra troca o domínio e infere a cardinalidade e a fonte dele")]
    public void Derivado_TrocaODominio()
    {
        DadoCandidato dado = Derivado("PERFIL");

        Result resultado = dado.AlterarDefinicao(
            Definicao(TipoDoDado.Opcao, ponto: "HABILITACAO", escopo: EscopoDado.Candidato), Catalogo(dado));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        dado.Should().BeEquivalentTo(new
        {
            Dominio = TipoDoDado.Opcao,
            Cardinalidade = QuantidadeDeValores.VariosValores,
            FonteValores = FonteValoresDado.Catalogo,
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
            FonteValores = FonteValoresDado.Catalogo,
            Escopo = EscopoDado.Candidato,
        });

    [Theory(DisplayName = "Só dado de opção tem vários valores: a redefinição para os demais tipos é recusada no campo da cardinalidade")]
    [InlineData(TipoDoDado.Numerico, null)]
    [InlineData(TipoDoDado.SimOuNao, null)]
    [InlineData(TipoDoDado.Texto, FormatoTexto.Livre)]
    [InlineData(TipoDoDado.Data, null)]
    [InlineData(TipoDoDado.Endereco, null)]
    public void Declarado_VariosValoresForaDeOpcao_RecusaNaCardinalidade(TipoDoDado dominio, FormatoTexto? formato)
    {
        DadoCandidato dado = Declarado("TEM_RENDA");

        dado.AlterarDefinicao(Definicao(dominio, QuantidadeDeValores.VariosValores, formato: formato), Catalogo(dado))
            .Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
                ("cardinalidade", DadoCandidatoErrorCodes.VariosValoresForaDeOpcao));
        dado.Cardinalidade.Should().Be(QuantidadeDeValores.ValorUnico);
    }

    [Fact(DisplayName = "Dado de opção aceita vários valores na redefinição")]
    public void Declarado_OpcaoComVariosValores_Aceita()
    {
        DadoCandidato dado = Declarado("TEM_RENDA");

        dado.AlterarDefinicao(Definicao(TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, FonteValoresDado.Catalogo), Catalogo(dado))
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Dado de sistema recusa a alteração dos eixos")]
    public void Sistema_Recusa()
    {
        DadoCandidato sistema = CriacaoDoDado.Criar(
            new DescritivoDoDado("COR_RACA", "Cor ou raça", "Descrição do dado."),
            OrigemDado.Declarado,
            "CAMPO_FORMULARIO:COR_RACA",
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel, Finalidade, Hipotese),
            sistema: true).Value!;

        sistema.AlterarDefinicao(Definicao(TipoDoDado.SimOuNao), Catalogo(sistema))
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada);
    }

    [Fact(DisplayName = "As recusas do cadastro acumulam, cada uma no campo do eixo, e o dado fica como estava")]
    public void Declarado_RecusasDoCadastro_AcumulamESemMutar()
    {
        DadoCandidato dado = Declarado("TEM_RENDA");

        Result resultado = dado.AlterarDefinicao(DefinicaoComEixosIncoerentes(), Catalogo(dado));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("fonteValores", DadoCandidatoErrorCodes.FonteValoresForaDeCategorico),
            ("formato", DadoCandidatoErrorCodes.FormatoObrigatorio),
            ("classificacaoProtecao", DadoCandidatoErrorCodes.ClassificacaoAbaixoDoMinimoDoDominio),
        ]);
        dado.Should().BeEquivalentTo(new { Dominio = TipoDoDado.SimOuNao, FonteValores = (FonteValoresDado?)null, ClassificacaoProtecao = ClassificacaoDeProtecao.Pessoal });
    }

    [Fact(DisplayName = "Hipótese legal que não cabe na classificação e formato fora de texto são recusados")]
    public void Declarado_HipoteseEFormato_Recusa()
    {
        DadoCandidato dado = Declarado("TEM_RENDA");

        Result resultado = dado.AlterarDefinicao(
            DeDeclarado(TipoDoDado.SimOuNao, FormatoTexto.Cpf, ClassificacaoDeProtecao.Sensivel, HipoteseLegalTratamento.ExecucaoContrato),
            Catalogo(dado));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("formato", DadoCandidatoErrorCodes.FormatoForaDeTexto),
            ("hipoteseLegal", DadoCandidatoErrorCodes.HipoteseLegalIncompativelComClassificacao),
        ]);
    }

    [Fact(DisplayName = "Derivado por regra de domínio texto é recusado no domínio")]
    public void Derivado_Texto_Recusa()
    {
        DadoCandidato dado = Derivado("PERFIL");

        dado.AlterarDefinicao(Definicao(TipoDoDado.Texto, classificacao: ClassificacaoDeProtecao.Pessoal), Catalogo(dado))
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "dominio",
                Error = new { Code = DadoCandidatoErrorCodes.DerivadoPorRegraSoBooleanoOuCategorico },
            });
    }

    [Fact(DisplayName = "O eixo que o tipo do dado infere não se informa")]
    public void EixoInferido_Informado_Recusa()
    {
        DadoCandidato derivado = Derivado("PERFIL");
        DadoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA");
        DadoCandidato agregado = Agregado("CATEGORIAS_RENDA", membro);

        derivado.AlterarDefinicao(Definicao(TipoDoDado.SimOuNao, cardinalidade: QuantidadeDeValores.VariosValores), Catalogo(derivado))
            .Errors.Should().ContainSingle().Which.Field.Should().Be("cardinalidade");
        agregado.AlterarDefinicao(Definicao(TipoDoDado.Opcao, escopo: EscopoDado.MembroGrupo), Catalogo(membro, agregado))
            .Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
            [
                ("dominio", DadoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoDado),
                ("escopo", DadoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoDado),
            ]);
    }

    [Fact(DisplayName = "Domínio que não comporta os valores cadastrados é recusado no campo do eixo")]
    public void Declarado_ComValores_RecusaDominioQueNaoOsComporta()
    {
        DadoCandidato dado = DeclaradoComValorDesativado();

        dado.AlterarDefinicao(DeDeclarado(TipoDoDado.SimOuNao), Catalogo(dado))
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "dominio",
                Error = new { Code = DadoCandidatoErrorCodes.DominioNaoComportaOsValores },
            }, "o valor desativado continua no dado, porque o código nunca é removido");
    }

    [Fact(DisplayName = "Fonte que não comporta os valores cadastrados é recusada no campo do eixo")]
    public void Declarado_ComValores_RecusaFonteQueNaoOsComporta()
    {
        DadoCandidato dado = DeclaradoComValorDesativado();

        dado.AlterarDefinicao(Definicao(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.OpcoesDoProcesso), Catalogo(dado))
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "fonteValores",
                Error = new { Code = DadoCandidatoErrorCodes.FonteNaoComportaOsValores },
            });
    }

    [Fact(DisplayName = "Domínio que deixa de valer as regras padrão do derivado é recusado no domínio")]
    public void Derivado_RegrasPadrao_RecusaDominioQueDeixaDeValer()
    {
        DadoCandidato renda = Declarado("TEM_RENDA");
        DadoCandidato derivado = Derivado("PERFIL");
        derivado.DefinirRegrasPadrao([Booleana(("TEM_RENDA", true))], Catalogo(renda, derivado)).IsSuccess.Should().BeTrue();

        Result resultado = derivado.AlterarDefinicao(Definicao(TipoDoDado.Opcao), Catalogo(renda, derivado));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("dominio");
        derivado.Dominio.Should().Be(TipoDoDado.SimOuNao);
    }

    private static DadoCandidato DeclaradoComEixosTrocados()
    {
        DadoCandidato dado = Declarado("TEM_RENDA");

        Result resultado = dado.AlterarDefinicao(
            Definicao(TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, FonteValoresDado.Catalogo, ponto: "HABILITACAO",
                escopo: EscopoDado.MembroGrupo, classificacao: ClassificacaoDeProtecao.Sensivel, finalidade: " Nova finalidade "),
            Catalogo(dado));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return dado;
    }

    private static DadoCandidato AgregadoComPontoEProtecaoTrocados()
    {
        DadoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA");
        DadoCandidato agregado = Agregado("CATEGORIAS_RENDA", membro);

        Result resultado = agregado.AlterarDefinicao(
            Definicao(dominio: null, ponto: "HABILITACAO", classificacao: ClassificacaoDeProtecao.Sensivel, escopo: null), Catalogo(membro, agregado));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return agregado;
    }

    private static DefinicaoDoDado DefinicaoComEixosIncoerentes() =>
        new(
            TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.Candidato,
            ClassificacaoDeProtecao.Publico, Finalidade, HipoteseLegalTratamento.Consentimento);

    private static DadoCandidato DeclaradoComValorDesativado()
    {
        DadoCandidato dado = Declarado("TIPO_RENDA", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        dado.AdicionarValorDominio("RURAL", "Rural", 0, ativo: true).IsSuccess.Should().BeTrue();
        dado.DesativarValor("RURAL").IsSuccess.Should().BeTrue();
        return dado;
    }
}
