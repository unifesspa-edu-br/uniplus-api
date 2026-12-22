namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PerfilVersoesTests
{
    private const string Consultar = "selecao:processos:consultar";
    private const string Publicar = "selecao:processos:publicar";
    private const string Dados = "selecao:inscricoes:ler-dados-pessoais";
    private const string Unidade = "unidade:inscricoes:operar";
    private const string Descricao = "Descrição válida.";
    private const string Motivo = "Versão proposta por engano.";

    private static readonly CatalogoDeTeste Catalogo = new();
    private static readonly ContextoDaVersao ComRevisaoAberta = new(NomeEmUsoPorOutroPerfil: false, RevisaoDasConcessoesAberta: true);
    private static readonly ContextoDaVersao NomeEmUso = new(NomeEmUsoPorOutroPerfil: true, RevisaoDasConcessoesAberta: false);

    [Fact(DisplayName = "Versão em vigor troca a vigência: a anterior se encerra, a nova abre e o nome acompanha")]
    public void EntrarEmVigor_SegundaVersao_TrocaAVigencia()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);
        VersaoDoPerfil primeira = perfil.VersaoVigente!;
        Criar(perfil, "Analista de processos", [Consultar, Publicar]);

        PerfisDeTeste.EntrarEmVigor(perfil, Catalogo).Troca.Should().NotBeNull();

        primeira.Situacao.Should().Be(SituacaoDaVersao.Encerrada);
        perfil.VersaoVigente!.Numero.Should().Be(2);
        perfil.Nome.Should().Be("Analista de processos");
        perfil.ComposicaoEmVigor.Should().Equal(Consultar, Publicar);
        perfil.Vigencias.Should().HaveCount(2);
        perfil.Vigencias.Count(v => v.Aberta).Should().Be(1);
        perfil.Vigencias.Single(v => v.VersaoId == primeira.Id).Ate.Should().Be(PerfisDeTeste.Instante);
        perfil.VersaoPendente.Should().BeNull();
    }

    [Fact(DisplayName = "Enquanto a nova versão aguarda o documento, a vigente segue decidindo o acesso")]
    public void VersaoPendente_NaoAlteraAComposicaoEmVigor()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);

        Criar(perfil, "Analista", [Consultar, Publicar]);

        perfil.ComposicaoEmVigor.Should().Equal(Consultar);
        perfil.VersaoPendente!.Numero.Should().Be(2);
    }

    [Fact(DisplayName = "Só uma versão pendente por perfil")]
    public void CriarVersao_ComPendente_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);

        CodigosDaRecusa(TentarCriar(perfil, "Analista", [Consultar]))
            .Should().Equal(PerfilErrorCodes.VersaoPendenteExistente);
    }

    [Fact(DisplayName = "Perfil desativado não aceita versão nova")]
    public void CriarVersao_PerfilInativo_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);
        PerfisDeTeste.Desativar(perfil, Catalogo);

        CodigosDaRecusa(TentarCriar(perfil, "Analista", [Consultar])).Should().Equal(PerfilErrorCodes.Inativo);
    }

    [Fact(DisplayName = "Nome em uso por outro perfil é recusado")]
    public void CriarVersao_NomeEmUso_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);

        CodigosDaRecusa(TentarCriar(perfil, "Outro nome", [Consultar], NomeEmUso))
            .Should().Equal(PerfilErrorCodes.NomeDuplicado);
    }

    [Fact(DisplayName = "Versão que muda o alcance do perfil vigente é recusada")]
    public void CriarVersao_AlcanceDiferenteDaVigente_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);

        DesfechoDaVersao desfecho = ProposicaoDaVersao.Propor(perfil,
            new PropostaDeVersao(
                PerfisDeTeste.Conteudo("Analista", Descricao, [Unidade], Catalogo),
                MotivoInformado.Normalizar(Motivo),
                null,
                PerfisDeTeste.AutoriaDoAutor,
                PerfisDeTeste.Instante),
            PerfisDeTeste.SemContexto,
            Catalogo);

        desfecho.Erro!.Code.Should().Be(PerfilErrorCodes.AlcanceAlterado);
        perfil.Versoes.Should().ContainSingle();
    }

    [Fact(DisplayName = "Acrescentar permissão a perfil com concessão não exige condição extra: a revisão das concessões cuida das concessões")]
    public void CriarVersao_AcrescimoComConcessao_Aceita() =>
        TentarCriar(PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo), "Analista", [Consultar, Dados, Publicar])
            .IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Com a revisão das concessões aberta a versão nova é recusada, com ou sem acréscimo")]
    public void CriarVersao_ComRevisaoAberta_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);

        CodigosDaRecusa(TentarCriar(perfil, "Analista", [Consultar, Publicar], ComRevisaoAberta))
            .Should().Equal(PerfilErrorCodes.RevisaoDasConcessoesAberta);
        CodigosDaRecusa(TentarCriar(perfil, "Analista", [Consultar], ComRevisaoAberta))
            .Should().Equal(PerfilErrorCodes.RevisaoDasConcessoesAberta);
    }

    [Fact(DisplayName = "Sem versão vigente a versão nova é uma nova primeira versão: o alcance e o nome podem mudar")]
    public void CriarVersao_AposCancelarAPrimeira_NaoCompara()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        Cancelar(perfil, perfil.VersaoPendente!.Id).Concluida.Should().BeTrue();

        PerfisDeTeste.Garantir(TentarCriar(perfil, "Operador de unidade", [Unidade]));

        perfil.VersaoPendente!.Numero.Should().Be(2);
        perfil.Nome.Should().Be("Operador de unidade");
        PerfisDeTeste.EntrarEmVigor(perfil, Catalogo).Troca.Should().NotBeNull();
        perfil.Alcance(Catalogo).Should().Be(TipoDeEscopo.Unidade);
    }

    [Fact(DisplayName = "Cancelar a pendente grava quem cancelou e mantém a vigente")]
    public void CancelarVersao_Pendente_GravaAutoriaEMantemAVigente()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);
        VersaoDoPerfil pendente = Criar(perfil, "Analista", [Consultar, Publicar]);

        Cancelar(perfil, pendente.Id).Concluida.Should().BeTrue();

        pendente.Situacao.Should().Be(SituacaoDaVersao.Cancelada);
        pendente.CanceladaPorContaId.Should().Be(PerfisDeTeste.Autor.ContaId);
        pendente.FormaDoCancelamento.Should().Be(FormaDoCancelamento.Pessoa);
        pendente.MotivoDoCancelamento.Should().Be(Motivo);
        pendente.CanceladaEm.Should().Be(PerfisDeTeste.Instante);
        perfil.VersaoVigente!.Numero.Should().Be(1);
    }

    [Fact(DisplayName = "Só a versão pendente se cancela")]
    public void CancelarVersao_Vigente_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);

        Cancelar(perfil, perfil.VersaoVigente!.Id).Erro!.Code.Should().Be(PerfilErrorCodes.VersaoNaoPendente);
    }

    [Fact(DisplayName = "Versão de outro perfil ou inexistente não é encontrada")]
    public void CancelarVersao_Inexistente_NaoEncontrada()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);

        Cancelar(perfil, Guid.NewGuid()).Erro!.Code.Should().Be(PerfilErrorCodes.VersaoNaoEncontrada);
    }

    [Fact(DisplayName = "Veredicto verificado de versão cancelada só grava o documento")]
    public void RegistrarVerificado_VersaoCancelada_SoGravaODocumento()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        VersaoDoPerfil versao = perfil.VersaoPendente!;
        DocumentoDaVersao documento = PerfisDeTeste.Garantir(DocumentosDoPerfil.Confirmar(perfil, versao.Id, "etag", PerfisDeTeste.Instante));
        Cancelar(perfil, versao.Id);

        Verificar(perfil, documento).Should().BeTrue();

        documento.Situacao.Should().Be(SituacaoDoAnexo.Verificado);
        versao.Situacao.Should().Be(SituacaoDaVersao.Cancelada);
        perfil.Vigencias.Should().BeEmpty();
        perfil.TemComposicaoEmVigor.Should().BeFalse();
    }

    [Fact(DisplayName = "O veredicto verificado só grava o documento: a versão segue pendente até a aprovação")]
    public void RegistrarVerificado_NaoColocaAVersaoEmVigor()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        DocumentoDaVersao documento = PerfisDeTeste.Garantir(
            DocumentosDoPerfil.Confirmar(perfil, perfil.VersaoPendente!.Id, "etag", PerfisDeTeste.Instante));

        Verificar(perfil, documento).Should().BeTrue();

        documento.Situacao.Should().Be(SituacaoDoAnexo.Verificado);
        perfil.VersaoPendente.Should().NotBeNull();
        perfil.Vigencias.Should().BeEmpty();
    }

    [Fact(DisplayName = "Veredicto repetido ou sem documento em verificação é ignorado")]
    public void RegistrarVerificado_Repetido_Ignora()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        DocumentoDaVersao documento = PerfisDeTeste.Garantir(
            DocumentosDoPerfil.Confirmar(perfil, perfil.VersaoPendente!.Id, "etag", PerfisDeTeste.Instante));

        Verificar(perfil, documento).Should().BeTrue();
        Verificar(perfil, documento).Should().BeFalse();
        DocumentosDoPerfil.RegistrarVerificado(perfil, Guid.NewGuid(), "a", PerfisDeTeste.Instante).Should().BeFalse();
    }

    [Fact(DisplayName = "Recusa do verificador libera outro documento para a mesma versão")]
    public void DocumentoRecusado_PermiteNovoDocumento()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        VersaoDoPerfil versao = perfil.VersaoPendente!;
        DocumentoDaVersao primeiro = PerfisDeTeste.Garantir(DocumentosDoPerfil.Confirmar(perfil, versao.Id, "etag", PerfisDeTeste.Instante));

        DocumentosDoPerfil.RegistrarRecusado(perfil, primeiro.Id, PerfisDeTeste.Instante).Should().BeTrue();
        DocumentoDaVersao segundo = PerfisDeTeste.Garantir(DocumentosDoPerfil.Novo(perfil, versao.Id, 4096));

        segundo.Id.Should().NotBe(primeiro.Id);
        segundo.Situacao.Should().Be(SituacaoDoAnexo.AguardandoEnvio);
        versao.Documento.Should().BeSameAs(segundo);
        versao.Documentos.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Novo documento só vale depois da recusa do anterior")]
    public void NovoDocumento_SemRecusa_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);

        CodigosDaRecusa(DocumentosDoPerfil.Novo(perfil, perfil.VersaoPendente!.Id, 10))
            .Should().Equal(PerfilErrorCodes.DocumentoNaoRecusado);
    }

    [Fact(DisplayName = "Novo documento com tamanho fora do limite é recusado")]
    public void NovoDocumento_TamanhoInvalido_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        DocumentoDaVersao documento = PerfisDeTeste.Garantir(DocumentosDoPerfil.Confirmar(perfil, perfil.VersaoPendente!.Id, "etag", PerfisDeTeste.Instante));
        DocumentosDoPerfil.RegistrarRecusado(perfil, documento.Id, PerfisDeTeste.Instante);

        CodigosDaRecusa(DocumentosDoPerfil.Novo(perfil, perfil.VersaoPendente.Id, 0)).Should().Equal(PerfilErrorCodes.DocumentoInvalido);
    }

    [Fact(DisplayName = "Perfil desativado não emite novo documento nem reemite o envio")]
    public void Documento_PerfilInativo_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        Guid versaoId = perfil.VersaoPendente!.Id;
        PerfisDeTeste.Desativar(perfil, Catalogo);

        CodigosDaRecusa(DocumentosDoPerfil.Novo(perfil, versaoId, 10)).Should().Equal(PerfilErrorCodes.Inativo);
        CodigosDaRecusa(DocumentosDoPerfil.ParaReemitirEnvio(perfil, versaoId)).Should().Equal(PerfilErrorCodes.Inativo);
    }

    [Fact(DisplayName = "O envio só se reemite enquanto o documento aguarda o PUT")]
    public void ReemitirEnvio_SoAguardandoEnvio()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        Guid versaoId = perfil.VersaoPendente!.Id;

        PerfisDeTeste.Garantir(DocumentosDoPerfil.ParaReemitirEnvio(perfil, versaoId)).Situacao.Should().Be(SituacaoDoAnexo.AguardandoEnvio);
        DocumentosDoPerfil.Confirmar(perfil, versaoId, "etag", PerfisDeTeste.Instante);

        CodigosDaRecusa(DocumentosDoPerfil.ParaReemitirEnvio(perfil, versaoId)).Should().Equal(PerfilErrorCodes.DocumentoNaoAguardaEnvio);
    }

    [Theory(DisplayName = "Confirmação sem ETag utilizável é recusada")]
    [InlineData(null)]
    [InlineData("  ")]
    public void ConfirmarDocumento_SemEtag_Recusa(string? etag)
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);

        Result<DocumentoDaVersao> resultado = DocumentosDoPerfil.Confirmar(perfil, perfil.VersaoPendente!.Id, etag, PerfisDeTeste.Instante);
        CodigosDaRecusa(resultado).Should().Equal(PerfilErrorCodes.DocumentoInvalido);
        TextoSemTermosTecnicosDeTeste.Conferir(resultado.Error!.Message, "Não foi possível confirmar o envio do arquivo. Envie o arquivo de novo.");
    }

    [Fact(DisplayName = "Confirmar de novo um documento já em verificação é recusado")]
    public void ConfirmarDocumento_Repetido_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        Guid versaoId = perfil.VersaoPendente!.Id;
        DocumentosDoPerfil.Confirmar(perfil, versaoId, "etag", PerfisDeTeste.Instante);

        CodigosDaRecusa(DocumentosDoPerfil.Confirmar(perfil, versaoId, "etag", PerfisDeTeste.Instante))
            .Should().Equal(PerfilErrorCodes.DocumentoNaoAguardaEnvio);
    }

    [Fact(DisplayName = "Confirmar o documento de versão que deixou de ser pendente é recusado")]
    public void ConfirmarDocumento_VersaoCancelada_Recusa()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        Guid versaoId = perfil.VersaoPendente!.Id;
        Cancelar(perfil, versaoId);

        CodigosDaRecusa(DocumentosDoPerfil.Confirmar(perfil, versaoId, "etag", PerfisDeTeste.Instante))
            .Should().Equal(PerfilErrorCodes.VersaoNaoPendente);
    }

    [Fact(DisplayName = "Só o documento verificado se lê")]
    public void DocumentoParaLeitura_SoVerificado()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        Guid versaoId = perfil.VersaoPendente!.Id;

        CodigosDaRecusa(DocumentosDoPerfil.ParaLeitura(perfil, versaoId)).Should().Equal(PerfilErrorCodes.DocumentoNaoVerificado);
        PerfisDeTeste.EntrarEmVigor(perfil, Catalogo);
        PerfisDeTeste.Garantir(DocumentosDoPerfil.ParaLeitura(perfil, versaoId)).Situacao.Should().Be(SituacaoDoAnexo.Verificado);
        CodigosDaRecusa(DocumentosDoPerfil.ParaLeitura(perfil, Guid.NewGuid())).Should().Equal(PerfilErrorCodes.VersaoNaoEncontrada);
    }

    [Fact(DisplayName = "As chaves do documento ficam sob o perfil e a versão")]
    public void Documento_ChavesPorPerfilEVersao()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        DocumentoDaVersao documento = perfil.VersaoPendente!.Documento!;
        string prefixo = $"autorizacao/perfil/{perfil.Id:D}/versao/{documento.VersaoId:D}/documento/{documento.Id:D}";

        documento.ChaveDeEnvio.Should().Be($"{prefixo}/envio");
        documento.ChaveDefinitiva.Should().Be($"{prefixo}/definitivo");
    }

    [Fact(DisplayName = "Perfil desativado: a pendente entra em vigor pela aprovação e o perfil segue desativado")]
    public void Aprovar_PerfilInativo_EntraEmVigor()
    {
        Perfil perfil = PerfisDeTeste.Pendente("Analista", Descricao, [Consultar], Catalogo);
        PerfisDeTeste.Desativar(perfil, Catalogo);

        PerfisDeTeste.EntrarEmVigor(perfil, Catalogo).Troca.Should().NotBeNull();

        perfil.Ativo.Should().BeFalse();
        perfil.TemComposicaoEmVigor.Should().BeTrue();
    }

    [Fact(DisplayName = "Reativar o perfil preserva a versão pendente")]
    public void DesativarEReativar_PreservaPendente()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], Catalogo);
        Criar(perfil, "Analista", [Consultar, Publicar]);

        PerfisDeTeste.Desativar(perfil, Catalogo);
        PerfisDeTeste.Reativar(perfil, Catalogo);

        perfil.VersaoPendente.Should().NotBeNull();
        perfil.VersaoVigente.Should().NotBeNull();
    }

    private static VersaoDoPerfil Criar(Perfil perfil, string nome, string[] permissoes) =>
        PerfisDeTeste.Garantir(TentarCriar(perfil, nome, permissoes));

    private static Result<VersaoDoPerfil> TentarCriar(
        Perfil perfil, string nome, string[] permissoes, ContextoDaVersao? contexto = null) =>
        PerfisDeTeste.CriarVersao(perfil,
            PerfisDeTeste.Conteudo(nome, Descricao, permissoes, Catalogo),
            contexto ?? PerfisDeTeste.SemContexto,
            PerfisDeTeste.AutoriaDoAutor,
            PerfisDeTeste.Instante,
            Catalogo);

    private static DesfechoDaVersao Cancelar(Perfil perfil, Guid versaoId) =>
        perfil.CancelarVersao(versaoId, PerfisDeTeste.Autor, Motivo, PerfisDeTeste.Instante);

    private static bool Verificar(Perfil perfil, DocumentoDaVersao documento) =>
        DocumentosDoPerfil.RegistrarVerificado(perfil, documento.Id, new string('b', 64), PerfisDeTeste.Instante);

    private static string[] CodigosDaRecusa(Result resultado) => [.. resultado.Errors.Select(e => e.Error.Code)];

    private static string[] CodigosDaRecusa<T>(Result<T> resultado) => [.. resultado.Errors.Select(e => e.Error.Code)];

    private sealed class CatalogoDeTeste : ICatalogoDePermissoesConsultavel
    {
        public bool Existe(string codigo) => true;

        public bool ReservadaAGovernanca(string codigo) => false;

        public bool DeUnidade(string codigo) => codigo.StartsWith("unidade:", StringComparison.Ordinal);

        public ClassificacaoDeProtecao Sensibilidade(string codigo) =>
            codigo == Dados ? ClassificacaoDeProtecao.Pessoal : ClassificacaoDeProtecao.Interno;
    }
}
