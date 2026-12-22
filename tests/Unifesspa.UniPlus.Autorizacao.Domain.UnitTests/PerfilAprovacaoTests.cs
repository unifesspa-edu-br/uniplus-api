namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Apoio;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class PerfilAprovacaoTests
{
    private const string Consultar = "selecao:processos:consultar";
    private const string Publicar = "selecao:processos:publicar";
    private const string Dados = CatalogoMutavelDeTeste.Dados;
    private const string Descricao = "Descrição válida.";

    private static readonly DateTimeOffset Agora = PerfisDeTeste.Instante;

    private readonly CatalogoMutavelDeTeste _catalogo = new();

    [Fact(DisplayName = "Acréscimo interno: a aprovação da gestão basta e a versão entra em vigor")]
    public void Aprovar_AcrescimoInterno_UmaEtapa()
    {
        Perfil perfil = PendenteVerificada([Consultar]);

        DesfechoDaVersao desfecho = Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor);

        desfecho.Concluida.Should().BeTrue();
        desfecho.Troca.Should().NotBeNull();
        perfil.VersaoVigente!.Decisoes.Should().ContainSingle().Which.Etapa.Should().Be(EtapaDaVersao.GestaoDeAcessos);
    }

    [Fact(DisplayName = "Acréscimo pessoal: a gestão aprova e a versão aguarda a proteção de dados")]
    public void Aprovar_AcrescimoPessoal_PrecisaDasDuasEtapas()
    {
        Perfil perfil = PendenteVerificada([Consultar, Dados]);

        DesfechoDaVersao gestao = Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor);
        gestao.Troca.Should().BeNull();
        perfil.VersaoPendente!.AprovadaPelaGestao.Should().BeTrue();

        DesfechoDaVersao protecao = Decidir(perfil, EtapaDaVersao.ProtecaoDeDados, PerfisDeTeste.AutoriaDaProtecaoDeDados);

        protecao.Troca.Should().NotBeNull();
        perfil.VersaoPendente.Should().BeNull();
        perfil.VersaoVigente!.DecisoesDoCiclo().Select(d => d.Etapa)
            .Should().Equal(EtapaDaVersao.GestaoDeAcessos, EtapaDaVersao.ProtecaoDeDados);
    }

    [Fact(DisplayName = "A proteção de dados não decide antes da gestão")]
    public void Aprovar_ProtecaoAntesDaGestao_EtapaInvalida()
    {
        Perfil perfil = PendenteVerificada([Consultar, Dados]);

        Decidir(perfil, EtapaDaVersao.ProtecaoDeDados, PerfisDeTeste.AutoriaDaProtecaoDeDados)
            .Erro!.Code.Should().Be(PerfilErrorCodes.EtapaInvalida);
    }

    [Fact(DisplayName = "Quem criou a versão não a decide em nenhuma etapa")]
    public void Aprovar_Criador_DecisorEAutor()
    {
        Perfil perfil = PendenteVerificada([Consultar]);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoAutor)
            .Erro!.Code.Should().Be(PerfilErrorCodes.DecisorEAutor);
    }

    [Fact(DisplayName = "A mesma pessoa não decide a gestão e a proteção de dados")]
    public void Aprovar_MesmaPessoaNasDuasEtapas_Recusa()
    {
        Perfil perfil = PendenteVerificada([Consultar, Dados]);
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor);

        Decidir(perfil, EtapaDaVersao.ProtecaoDeDados, PerfisDeTeste.AutoriaDoGestor)
            .Erro!.Code.Should().Be(PerfilErrorCodes.MesmoDecisorNasDuasEtapas);
    }

    [Fact(DisplayName = "Ter concessão do perfil não impede decidir e a trilha registra o dado")]
    public void Aprovar_DecisorComRevisaoAberta_RegistraNaTrilha()
    {
        Perfil perfil = PendenteVerificada([Consultar]);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.Autoria(PerfisDeTeste.Gestor, temConcessao: true))
            .Concluida.Should().BeTrue();

        DecisaoDaVersao decisao = perfil.VersaoVigente!.Decisoes.Single();
        decisao.DecisorTemConcessao.Should().BeTrue();
        decisao.DecisorEmail.Should().Be("betina.neves@unifesspa.edu.br");
        decisao.DecisorNome.Should().Be("Betina Neves");
    }

    [Fact(DisplayName = "A mesma etapa não se decide duas vezes no ciclo")]
    public void Aprovar_EtapaJaDecidida_Recusa()
    {
        Perfil perfil = PendenteVerificada([Consultar, Dados]);
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.Autoria(PerfisDeTeste.ProtecaoDeDados))
            .Erro!.Code.Should().Be(PerfilErrorCodes.EtapaJaDecidida);
    }

    [Fact(DisplayName = "Aprovar antes de o documento ser verificado é recusado")]
    public void Aprovar_SemDocumentoVerificado_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], _catalogo);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor)
            .Erro!.Code.Should().Be(PerfilErrorCodes.DocumentoNaoVerificado);
    }

    [Fact(DisplayName = "A recusa exige motivo, encerra a versão e nunca a aprova")]
    public void Recusar_EncerraAVersao()
    {
        Perfil perfil = PendenteVerificada([Consultar]);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, ResultadoDaDecisao.Recusado, null)
            .Erro!.Code.Should().Be(PerfilErrorCodes.MotivoInvalido);
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, ResultadoDaDecisao.Recusado, "Fora do escopo.")
            .Concluida.Should().BeTrue();

        VersaoDoPerfil recusada = perfil.UltimaVersaoEncerradaSemVigor!;
        recusada.Situacao.Should().Be(SituacaoDaVersao.Recusada);
        recusada.Decisoes.Single().Motivo.Should().Be("Fora do escopo.");
        perfil.TemComposicaoEmVigor.Should().BeFalse();
    }

    [Fact(DisplayName = "A pendente vencida expira ao ser decidida e não entra em vigor")]
    public void Aprovar_AposOPrazo_Expira()
    {
        Perfil perfil = PendenteVerificada([Consultar]);
        VersaoDoPerfil versao = perfil.VersaoPendente!;
        DateTimeOffset noPrazoExato = Agora.AddDays(VersaoDoPerfil.PrazoDaAprovacaoEmDias);

        DesfechoDaVersao desfecho = Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, instante: noPrazoExato);

        desfecho.Erro!.Code.Should().Be(PerfilErrorCodes.VersaoExpirada);
        desfecho.Gravar.Should().BeTrue();
        versao.Situacao.Should().Be(SituacaoDaVersao.Expirada);
        versao.ExpiradaEm.Should().Be(noPrazoExato);
        perfil.UltimaVersaoEncerradaSemVigor.Should().BeSameAs(versao);
    }

    [Fact(DisplayName = "Toda operação sobre a versão já expirada responde versão expirada, em qualquer tentativa")]
    public void VersaoExpirada_TodaOperacaoRecusaPeloPrazo()
    {
        Perfil perfil = PendenteVerificada([Consultar]);
        Guid versaoId = perfil.VersaoPendente!.Id;
        perfil.MaterializarExpiracao(Agora.AddDays(VersaoDoPerfil.PrazoDaAprovacaoEmDias)).Should().BeTrue();

        for (int tentativa = 0; tentativa < 2; tentativa++)
        {
            CodigosNaVersaoExpirada(perfil, versaoId).Should().AllBe(PerfilErrorCodes.VersaoExpirada);
        }
    }

    private string[] CodigosNaVersaoExpirada(Perfil perfil, Guid versaoId) =>
    [
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, versaoId: versaoId).Erro!.Code,
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, ResultadoDaDecisao.Recusado, "Fora do escopo.", versaoId: versaoId).Erro!.Code,
        perfil.CancelarVersao(versaoId, PerfisDeTeste.Autor, "Motivo.", Agora).Erro!.Code,
        DocumentosDoPerfil.Novo(perfil, versaoId, 1024).Errors.Single().Error.Code,
        DocumentosDoPerfil.ParaReemitirEnvio(perfil, versaoId).Errors.Single().Error.Code,
        DocumentosDoPerfil.Confirmar(perfil, versaoId, "etag", Agora).Errors.Single().Error.Code,
    ];

    [Fact(DisplayName = "No perfil desativado, a versão expirada responde versão expirada ao novo documento e à reemissão")]
    public void VersaoExpirada_PerfilDesativado_RecusaPeloPrazo()
    {
        Perfil perfil = PendenteVerificada([Consultar]);
        Guid versaoId = perfil.VersaoPendente!.Id;
        PerfisDeTeste.Desativar(perfil, _catalogo);
        perfil.MaterializarExpiracao(Agora.AddDays(VersaoDoPerfil.PrazoDaAprovacaoEmDias)).Should().BeTrue();

        for (int tentativa = 0; tentativa < 2; tentativa++)
        {
            DocumentosDoPerfil.Novo(perfil, versaoId, 1024).Errors.Single().Error.Code.Should().Be(PerfilErrorCodes.VersaoExpirada);
            DocumentosDoPerfil.ParaReemitirEnvio(perfil, versaoId).Errors.Single().Error.Code.Should().Be(PerfilErrorCodes.VersaoExpirada);
        }
    }

    [Fact(DisplayName = "O prazo conta da criação e não reinicia na troca de etapa")]
    public void Aprovar_TrocaDeEtapa_NaoReiniciaOPrazo()
    {
        Perfil perfil = PendenteVerificada([Consultar, Dados]);
        VersaoDoPerfil versao = perfil.VersaoPendente!;
        DateTimeOffset expiraEm = versao.ExpiraEm!.Value;
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, instante: Agora.AddDays(14));

        versao.ExpiraEm.Should().Be(expiraEm);
        Decidir(perfil, EtapaDaVersao.ProtecaoDeDados, PerfisDeTeste.AutoriaDaProtecaoDeDados, instante: expiraEm)
            .Erro!.Code.Should().Be(PerfilErrorCodes.VersaoExpirada);
    }

    [Fact(DisplayName = "A materialização do prazo expira só a pendente vencida")]
    public void MaterializarExpiracao_SoVencida()
    {
        Perfil perfil = PendenteVerificada([Consultar]);

        perfil.MaterializarExpiracao(Agora.AddDays(14)).Should().BeFalse();
        perfil.MaterializarExpiracao(Agora.AddDays(15)).Should().BeTrue();
        perfil.MaterializarExpiracao(Agora.AddDays(16)).Should().BeFalse();
    }

    [Fact(DisplayName = "Recálculo para menos: a classe deixa de exigir a proteção de dados e as aprovações caem")]
    public void Decidir_ClasseDeixaDeExigir_DescartaAsAprovacoes()
    {
        Perfil perfil = PendenteVerificada([Consultar, Dados]);
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor);
        _catalogo.SensibilidadeDosDados = ClassificacaoDeProtecao.Interno;

        DesfechoDaVersao desfecho = Decidir(perfil, EtapaDaVersao.ProtecaoDeDados, PerfisDeTeste.AutoriaDaProtecaoDeDados);

        desfecho.Erro!.Code.Should().Be(PerfilErrorCodes.AprovacoesDescartadas);
        desfecho.Gravar.Should().BeTrue();
        desfecho.Descartadas.Should().ContainSingle();
        desfecho.Recalculo.Should().Match<RecalculoDaAprovacao>(r => r.ExigiaAntes && !r.ExigeAgora && r.CicloAnterior == 1);
        perfil.VersaoPendente!.Should().Match<VersaoDoPerfil>(v =>
            !v.ExigeProtecaoDeDados && v.CicloDeAprovacao == 2 && !v.DecisoesDoCiclo().Any() && v.Recalculos.Count == 1);
    }

    [Fact(DisplayName = "Recálculo para mais: a classe passa a exigir a proteção de dados e recomeça pela gestão")]
    public void Decidir_ClassePassaAExigir_DescartaAsAprovacoes()
    {
        _catalogo.SensibilidadeDosDados = ClassificacaoDeProtecao.Interno;
        Perfil perfil = PendenteVerificada([Consultar, Dados]);
        _catalogo.SensibilidadeDosDados = ClassificacaoDeProtecao.Pessoal;

        DesfechoDaVersao desfecho = Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor);

        desfecho.Erro!.Code.Should().Be(PerfilErrorCodes.AprovacoesDescartadas);
        desfecho.Descartadas.Should().BeEmpty();
        desfecho.Recalculo.Should().Match<RecalculoDaAprovacao>(r => !r.ExigiaAntes && r.ExigeAgora);
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor).Troca.Should().BeNull();
        perfil.VersaoPendente!.ExigeProtecaoDeDados.Should().BeTrue();
    }

    [Fact(DisplayName = "O alcance que mudou no catálogo entre a criação e a aprovação recusa a aprovação")]
    public void Aprovar_AlcanceMudouNoCatalogo_Recusa()
    {
        Perfil perfil = PendenteVerificada([Consultar]);
        _catalogo.DeUnidadeExtras.Add(Consultar);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor)
            .Erro!.Code.Should().Be(PerfilErrorCodes.AlcanceAlterado);
    }

    [Fact(DisplayName = "Permissão que saiu do catálogo ou virou reservada recusa a aprovação")]
    public void Aprovar_ConteudoForaDoCatalogo_Recusa()
    {
        Perfil perfil = PendenteVerificada([Consultar]);
        _catalogo.Reservadas.Add(Consultar);
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor)
            .Erro!.Code.Should().Be(PerfilErrorCodes.PermissaoReservada);

        _catalogo.Reservadas.Clear();
        _catalogo.Inexistentes.Add(Consultar);
        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor)
            .Erro!.Code.Should().Be(PerfilErrorCodes.PermissaoInexistente);
    }

    [Fact(DisplayName = "Nome que outro perfil tomou recusa a aprovação")]
    public void Aprovar_NomeTomado_Recusa()
    {
        Perfil perfil = PendenteVerificada([Consultar]);

        perfil.Decidir(Pedido(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor), NomeEmUso, _catalogo)
            .Erro!.Code.Should().Be(PerfilErrorCodes.NomeDuplicado);
    }

    [Fact(DisplayName = "Acréscimo a perfil com concessão entra em vigor na aprovação, protegido ou não")]
    public void Aprovar_AcrescimoComConcessao_EntraEmVigor()
    {
        Perfil interno = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], _catalogo);
        Verificada(interno, [Consultar, Publicar]);

        Decidir(interno, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor).Troca.Should().NotBeNull();
    }

    [Fact(DisplayName = "A versão que só muda nome ou descrição exige apenas a gestão")]
    public void Aprovar_SemAcrescimo_UmaEtapa()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar, Dados], _catalogo);
        PerfisDeTeste.Garantir(PerfisDeTeste.CriarVersao(perfil,
            PerfisDeTeste.Conteudo("Analista sênior", Descricao, [Consultar, Dados], _catalogo),
            PerfisDeTeste.SemContexto,
            PerfisDeTeste.AutoriaDoAutor,
            Agora,
            _catalogo));
        VersaoDoPerfil nova = perfil.VersaoPendente!;
        nova.ExigeProtecaoDeDados.Should().BeFalse();
        Verificar(perfil);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor).Troca.Should().NotBeNull();
        perfil.Nome.Should().Be("Analista sênior");
    }

    [Fact(DisplayName = "A primeira versão classifica pelo conjunto inteiro")]
    public void Criar_PrimeiraVersao_ClassificaPeloConjunto()
    {
        PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], _catalogo).VersaoPendente!.ExigeProtecaoDeDados.Should().BeFalse();
        PerfisDeTeste.Pendente("Analista", Descricao, [Consultar, Dados], _catalogo).VersaoPendente!.ExigeProtecaoDeDados.Should().BeTrue();
    }

    [Fact(DisplayName = "O perfil de governança não decide nem cancela versão")]
    public void Governanca_Imutavel()
    {
        Perfil perfil = Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos);

        Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, versaoId: Guid.NewGuid())
            .Erro!.Code.Should().Be(PerfilErrorCodes.GovernancaImutavel);
        perfil.CancelarVersao(Guid.NewGuid(), PerfisDeTeste.Gestor, "Motivo.", Agora)
            .Erro!.Code.Should().Be(PerfilErrorCodes.GovernancaImutavel);
    }

    [Fact(DisplayName = "Cancelar exige motivo e a pendente vencida expira em vez de cancelar")]
    public void Cancelar_ExigeMotivoEMaterializaOPrazo()
    {
        Perfil perfil = PendenteVerificada([Consultar]);
        Guid versaoId = perfil.VersaoPendente!.Id;

        perfil.CancelarVersao(versaoId, PerfisDeTeste.Autor, "  ", Agora).Erro!.Code.Should().Be(PerfilErrorCodes.MotivoInvalido);
        perfil.CancelarVersao(versaoId, PerfisDeTeste.Autor, new string('x', 501), Agora).Erro!.Code.Should().Be(PerfilErrorCodes.MotivoInvalido);
        perfil.CancelarVersao(versaoId, PerfisDeTeste.Autor, "Motivo.", Agora.AddDays(15))
            .Erro!.Code.Should().Be(PerfilErrorCodes.VersaoExpirada);
        perfil.UltimaVersaoEncerradaSemVigor!.Situacao.Should().Be(SituacaoDaVersao.Expirada);
    }

    [Theory(DisplayName = "A recusa e o cancelamento conferem o limite do motivo em runas")]
    [InlineData(500, "a", true)]
    [InlineData(501, "a", false)]
    [InlineData(500, "😀", true)]
    [InlineData(501, "😀", false)]
    public void DecidirECancelar_MotivoNoLimite_Valida(int tamanho, string caractere, bool aceita)
    {
        Perfil recusado = PendenteVerificada([Consultar]);
        Perfil cancelado = PendenteVerificada([Consultar]);
        string motivo = string.Concat(Enumerable.Repeat(caractere, tamanho));

        Decidir(recusado, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor, ResultadoDaDecisao.Recusado, motivo).Concluida.Should().Be(aceita);
        cancelado.CancelarVersao(cancelado.VersaoPendente!.Id, PerfisDeTeste.Autor, motivo, Agora).Concluida.Should().Be(aceita);
        if (aceita)
        {
            recusado.UltimaVersaoEncerradaSemVigor!.Decisoes.Single().Motivo.Should().Be(motivo);
            cancelado.UltimaVersaoEncerradaSemVigor!.MotivoDoCancelamento.Should().Be(motivo);
        }
    }

    [Theory(DisplayName = "A aprovação respeita o limite do nome em unidades UTF-16")]
    [InlineData(120, "a", true)]
    [InlineData(121, "a", false)]
    [InlineData(60, "😀", true)]
    [InlineData(61, "😀", false)]
    public void Aprovar_NomeNoLimite_Valida(int tamanho, string caractere, bool aceita)
    {
        string nome = string.Concat(Enumerable.Repeat(caractere, tamanho));
        Result<ConteudoDaVersao> conteudo = ConteudoDaVersao.Validar(nome, Descricao, [Consultar], PerfisDeTeste.Protocolo, PerfisDeTeste.TamanhoDoDocumento, _catalogo);

        conteudo.IsSuccess.Should().Be(aceita);
        if (aceita)
        {
            Perfil perfil = PerfisDeTeste.Garantir(Perfil.Criar(conteudo.Value!, PerfisDeTeste.AutoriaDoAutor, Agora, _catalogo));
            Verificar(perfil);
            Decidir(perfil, EtapaDaVersao.GestaoDeAcessos, PerfisDeTeste.AutoriaDoGestor).Concluida.Should().BeTrue();
            perfil.Nome.Should().Be(nome);
        }
    }

    private static readonly ContextoDaVersao NomeEmUso = new(NomeEmUsoPorOutroPerfil: true, RevisaoDasConcessoesAberta: false);

    private Perfil PendenteVerificada(string[] permissoes)
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, permissoes, _catalogo);
        Verificar(perfil);

        return perfil;
    }

    private void Verificada(Perfil perfil, string[] permissoes)
    {
        PerfisDeTeste.Garantir(PerfisDeTeste.CriarVersao(perfil,
            PerfisDeTeste.Conteudo("Analista", Descricao, permissoes, _catalogo),
            PerfisDeTeste.SemContexto,
            PerfisDeTeste.AutoriaDoAutor,
            Agora,
            _catalogo));
        Verificar(perfil);
    }

    private static void Verificar(Perfil perfil)
    {
        DocumentoDaVersao documento = PerfisDeTeste.Garantir(
            DocumentosDoPerfil.Confirmar(perfil, perfil.VersaoPendente!.Id, "etag-de-teste", Agora));
        DocumentosDoPerfil.RegistrarVerificado(perfil, documento.Id, new string('a', 64), Agora);
    }

    private static PedidoDeDecisaoDaVersao Pedido(
        Perfil perfil,
        EtapaDaVersao etapa,
        AutoriaDaVersao autoria,
        ResultadoDaDecisao resultado = ResultadoDaDecisao.Aprovado,
        string? motivo = null,
        DateTimeOffset? instante = null,
        Guid? versaoId = null) =>
        new(versaoId ?? perfil.VersaoPendente!.Id, etapa, resultado, MotivoInformado.Normalizar(motivo), autoria, instante ?? Agora);

    private DesfechoDaVersao Decidir(
        Perfil perfil,
        EtapaDaVersao etapa,
        AutoriaDaVersao autoria,
        ResultadoDaDecisao resultado = ResultadoDaDecisao.Aprovado,
        string? motivo = null,
        DateTimeOffset? instante = null,
        Guid? versaoId = null) =>
        perfil.Decidir(Pedido(perfil, etapa, autoria, resultado, motivo, instante, versaoId), PerfisDeTeste.SemContexto, _catalogo);
}
