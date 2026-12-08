namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.AprovacaoDeTeste;

/// <summary>
/// O circuito de aprovação da proteção de dados do dado (ADR-0153), do administrador e de sistema:
/// o que o deixa pendente, as transições e o que cada recusa protege.
/// </summary>
public sealed class AprovacaoDaProtecaoDoDadoTests
{
    [Fact(DisplayName = "O ajuste do dado recusa a recomendação igual à atual")]
    public void Dado_RecomendarAjusteIgualAAtual_Recusado()
    {
        DadoCandidato dado = Solicitado(NovoDado());

        dado.RecomendarAjusteDaProtecao(ClassificacaoDeProtecao.Pessoal, null, Caroline, Terca).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(ProtecaoDoCatalogoErrorCodes.RecomendacaoIgualAAtual);
    }

    [Fact(DisplayName = "O ajuste do dado recusa a recomendação que a hipótese legal não admite")]
    public void Dado_RecomendarAjusteQueAHipoteseNaoAdmite_Recusado()
    {
        DadoCandidato dado = Solicitado(NovoDadoComHipotese(HipoteseLegalTratamento.ExecucaoContrato));

        dado.RecomendarAjusteDaProtecao(ClassificacaoDeProtecao.Sensivel, null, Caroline, Terca).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(ProtecaoDoCatalogoErrorCodes.RecomendacaoIncompativelComAHipoteseLegal);
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Solicitada);
    }

    [Fact(DisplayName = "No dado de sistema o domínio, a cardinalidade, o escopo, a fonte ou o formato fora do vocabulário saem como erro de vocabulário no campo, e não como definição travada")]
    public void DadoDeSistema_TokenForaDoVocabulario_ErroDeVocabularioNoCampo()
    {
        DadoCandidato dado = DadoAprovado(NovoDadoDeSistema());

        Result resultado = dado.AlterarDefinicao(DefinicaoComEixosDesconhecidos(dado), Catalogo(dado));

        resultado.Errors.Select(static e => e.Field).Should().BeEquivalentTo("dominio", "cardinalidade", "escopo", "fonteValores", "formato");
        resultado.Errors.Should().NotContain(e => e.Error.Code == DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada);
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);
    }

    [Fact(DisplayName = "No dado de sistema o ponto de resolução não informado não conta como troca; o diferente é recusado")]
    public void DadoDeSistema_PontoDeResolucaoNaoInformado_NaoRecusa()
    {
        DadoCandidato dado = DadoAprovado(NovoDadoDeSistema());

        Result semPonto = dado.AlterarDefinicao(
            Definicao(dado, hipotese: HipoteseLegalTratamento.ExercicioRegularDeDireitos) with { PontoResolucao = null! }, Catalogo(dado));
        Result outroPonto = dado.AlterarDefinicao(Definicao(dado) with { PontoResolucao = "HABILITACAO" }, Catalogo(dado));

        semPonto.IsSuccess.Should().BeTrue(semPonto.Error?.Message);
        dado.HipoteseLegal.Should().Be(HipoteseLegalTratamento.ExercicioRegularDeDireitos);
        outroPonto.Error!.Code.Should().Be(DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada);
    }

    [Fact]
    public void DadoDeSistema_PontoForaDoConjunto_RecusaSomenteOCampo()
    {
        DadoCandidato dado = DadoAprovado(NovoDadoDeSistema());
        Result resultado = dado.AlterarDefinicao(Definicao(dado) with { PontoResolucao = "FASE_INEXISTENTE" }, Catalogo(dado));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("pontoResolucao", DadoCandidatoErrorCodes.PontoResolucaoInvalido));
    }

    [Fact(DisplayName = "O dado fora de solicitação não é devolvido")]
    public void Dado_DevolverSemSolicitacao_Recusado()
    {
        NovoDado().DevolverProtecao("Dado desnecessário.", Caroline, Terca).Error!.Code
            .Should().Be(ProtecaoDoCatalogoErrorCodes.ItemForaDeSolicitacao);
    }

    [Fact(DisplayName = "Salvar o descritivo do dado devolvido o devolve a pendente")]
    public void Dado_AlterarDescritivoDoDevolvido_VoltaAPendente()
    {
        DadoCandidato dado = Categorico();
        dado.DevolverProtecao("Dado desnecessário.", Caroline, Terca);

        dado.AlterarDescritivo("Outro nome", "Escolaridade do candidato.", null).IsSuccess.Should().BeTrue();

        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);
    }

    [Fact(DisplayName = "Salvar o valor do dado com ajuste recomendado o devolve a pendente")]
    public void Dado_CorrigirValorDoAjusteRecomendado_VoltaAPendente()
    {
        DadoCandidato dado = Categorico();
        dado.RecomendarAjusteDaProtecao(ClassificacaoDeProtecao.Sensivel, null, Caroline, Terca);

        dado.CorrigirValor("MEDIO", "Ensino médio completo", null).IsSuccess.Should().BeTrue();

        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);
    }

    [Fact(DisplayName = "Salvar a definição do dado devolvido o devolve a pendente")]
    public void Dado_AlterarDefinicaoDoDevolvido_VoltaAPendente()
    {
        DadoCandidato dado = Categorico();
        dado.DevolverProtecao("Dado desnecessário.", Caroline, Terca);

        dado.AlterarDefinicao(Definicao(dado), Catalogo(dado)).IsSuccess.Should().BeTrue();

        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);
    }

    [Fact(DisplayName = "Salvar as regras padrão do derivado devolvido o devolve a pendente")]
    public void Dado_DefinirRegrasDoDevolvido_VoltaAPendente()
    {
        DadoCandidato dado = CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado("TEM_RENDA_DERIVADA", "Tem renda derivada", "Se o candidato tem renda."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, null, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        dado.SolicitarAprovacaoDaProtecao(Isabella, Segunda);
        dado.DevolverProtecao("Dado desnecessário.", Caroline, Terca);

        dado.DefinirRegrasPadrao([], Catalogo(dado)).IsSuccess.Should().BeTrue();

        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);
    }

    [Fact(DisplayName = "Salvar o descritivo do dado aprovado o mantém aprovado")]
    public void Dado_AlterarDescritivoDoAprovado_MantemAprovado()
    {
        DadoCandidato dado = DadoAprovado(NovoDado());

        dado.AlterarDescritivo("Outro nome", "Outra descrição do dado.", null).IsSuccess.Should().BeTrue();

        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);
    }

    [Fact(DisplayName = "O dado do administrador nasce pendente")]
    public void Dado_NasceComoPendente() =>
        NovoDado().Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);

    [Fact(DisplayName = "Mudar a classificação do dado aprovado o devolve a pendente; mudar só o nome, a descrição ou o componente não")]
    public void Dado_SoAProtecaoReiniciaOCircuito()
    {
        DadoCandidato dado = DadoAprovado(NovoDado());

        dado.AlterarDescritivo("Outro nome", "Outra descrição do dado.", ComponenteDeExibicao.Moeda).IsSuccess.Should().BeTrue();
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);

        dado.AlterarDefinicao(Definicao(dado, classificacao: ClassificacaoDeProtecao.Sensivel, hipotese: HipoteseLegalTratamento.TutelaDaSaude), Catalogo(dado))
            .IsSuccess.Should().BeTrue();
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);
    }

    [Fact(DisplayName = "No dado de sistema o nome, a descrição e o componente se editam sem tirar a aprovação")]
    public void DadoDeSistema_MudarAApresentacao_MantemAprovado()
    {
        DadoCandidato dado = DadoAprovado(NovoDadoDeSistema());

        dado.AlterarDescritivo("Cor ou raça autodeclarada", "Conforme o IBGE.", ComponenteDeExibicao.Situacao).IsSuccess.Should().BeTrue();

        dado.ComponenteExibicao.Should().Be(ComponenteDeExibicao.Situacao);
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);
    }

    [Fact(DisplayName = "No dado de sistema a hipótese legal se edita e o deixa pendente")]
    public void DadoDeSistema_MudarAHipoteseLegal_VoltaAPendente()
    {
        DadoCandidato dado = DadoAprovado(NovoDadoDeSistema());

        Result resultado = dado.AlterarDefinicao(Definicao(dado, hipotese: HipoteseLegalTratamento.ExercicioRegularDeDireitos), Catalogo(dado));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        dado.HipoteseLegal.Should().Be(HipoteseLegalTratamento.ExercicioRegularDeDireitos);
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);
    }

    [Fact(DisplayName = "No dado de sistema a definição continua travada e o dado não muda")]
    public void DadoDeSistema_MudarODominio_RecusadoSemMutar()
    {
        DadoCandidato dado = DadoAprovado(NovoDadoDeSistema());

        Result resultado = dado.AlterarDefinicao(
            Definicao(dado, dominio: TipoDoDado.SimOuNao, classificacao: ClassificacaoDeProtecao.Sensivel, hipotese: HipoteseLegalTratamento.TutelaDaSaude), Catalogo(dado));

        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada);
        resultado.Error.Message.Should().Contain("domínio").And.Contain("travados");
        dado.Dominio.Should().Be(TipoDoDado.Opcao);
        dado.ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Pessoal);
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);
    }

    [Fact(DisplayName = "Aceitar a recomendação vale para o dado de sistema e não muda o resto da definição")]
    public void DadoDeSistema_AceitarARecomendacao_AprovaComAClassificacaoIndicada()
    {
        DadoCandidato dado = NovoDadoDeSistema();
        dado.SolicitarAprovacaoDaProtecao(Isabella, Segunda);
        dado.RecomendarAjusteDaProtecao(ClassificacaoDeProtecao.Sensivel, null, Caroline, Terca).IsSuccess.Should().BeTrue();

        Result resultado = dado.AceitarRecomendacaoDaProtecao(Isabella, Quarta, Catalogo(dado));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        dado.Should().BeEquivalentTo(new { ClassificacaoProtecao = ClassificacaoDeProtecao.Sensivel, Codigo = "COR_RACA", Dominio = TipoDoDado.Opcao, SemeadoPeloSistema = true });
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);
        dado.Aprovacao.AceitaPor.Should().Be(Isabella);
    }

    [Fact(DisplayName = "O ajuste não recomenda classificação abaixo do mínimo do domínio do dado")]
    public void Dado_RecomendarAjusteAbaixoDoMinimoDoDominio_Recusado()
    {
        DadoCandidato dado = NovoDado(TipoDoDado.Texto);
        dado.SolicitarAprovacaoDaProtecao(Isabella, Segunda);

        Result resultado = dado.RecomendarAjusteDaProtecao(ClassificacaoDeProtecao.Publico, null, Caroline, Terca);

        resultado.Errors.Should().ContainSingle(e => e.Field == "classificacaoRecomendada")
            .Which.Error.Code.Should().Be(DadoCandidatoErrorCodes.ClassificacaoAbaixoDoMinimoDoDominio);
        dado.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Solicitada);
    }

    private static DadoCandidato NovoDado(TipoDoDado dominio = TipoDoDado.SimOuNao) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("TEM_RENDA", "Tem renda", "Se o candidato tem renda."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, null, dominio == TipoDoDado.Texto ? FormatoTexto.Livre : null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private static DadoCandidato NovoDadoDeSistema() =>
        CriacaoDoDado.Criar(
            new DescritivoDoDado("COR_RACA", "Cor ou raça", "Cor ou raça que o candidato declara."),
            OrigemDado.Declarado,
            "CAMPO_FORMULARIO:COR_RACA",
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal),
            sistema: true).Value!;

    private static DadoCandidato NovoDadoComHipotese(HipoteseLegalTratamento hipotese) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("TEM_CONTRATO", "Tem contrato", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, hipotese)).Value!;

    private static DadoCandidato Categorico()
    {
        DadoCandidato dado = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("ESCOLARIDADE", "Escolaridade", "Escolaridade do candidato."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        dado.AdicionarValorDominio("MEDIO", "Ensino médio", 0, ativo: true);
        return Solicitado(dado);
    }

    private static DadoCandidato Solicitado(DadoCandidato dado)
    {
        dado.SolicitarAprovacaoDaProtecao(Isabella, Segunda);
        return dado;
    }

    private static DefinicaoDoDado DefinicaoComEixosDesconhecidos(DadoCandidato dado) =>
        Definicao(dado) with
        {
            Dominio = CodigoInformado<TipoDoDado>.Ler("INEXISTENTE"),
            Cardinalidade = CodigoInformado<QuantidadeDeValores>.Ler("INEXISTENTE"),
            Escopo = CodigoInformado<EscopoDado>.Ler("INEXISTENTE"),
            FonteValores = CodigoInformado<FonteValoresDado>.Ler("INEXISTENTE"),
            Formato = CodigoInformado<FormatoTexto>.Ler("INEXISTENTE"),
        };

    private static DadoCandidato DadoAprovado(DadoCandidato dado)
    {
        dado.SolicitarAprovacaoDaProtecao(Isabella, Segunda);
        dado.AprovarProtecao(Caroline, Terca);
        return dado;
    }

    private static DefinicaoDoDado Definicao(
        DadoCandidato dado,
        TipoDoDado? dominio = null,
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal,
        HipoteseLegalTratamento hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal) =>
        new(
            dominio ?? dado.Dominio, dado.Cardinalidade, dado.FonteValores, dado.Formato, dado.PontoResolucao, dado.Escopo,
            classificacao, Finalidade, hipotese);

    private static CatalogoDeDados Catalogo(params DadoCandidato[] dados) => new(dados, []);
}
