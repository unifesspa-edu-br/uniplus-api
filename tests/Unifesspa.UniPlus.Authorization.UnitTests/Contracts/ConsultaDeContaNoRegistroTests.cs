namespace Unifesspa.UniPlus.Authorization.UnitTests.Contracts;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

using static Unifesspa.UniPlus.Authorization.UnitTests.Decisao.CenariosDeDecisao;

/// <summary>
/// O registro de acesso da consulta de conta pelo CPF: as duas entradas de uma busca, a recusa que só admite a busca não
/// executada e a banca solicitada que acompanha o registro sem banca resolvida.
/// </summary>
public sealed class ConsultaDeContaNoRegistroTests
{
    private static readonly Guid Execucao = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();

    [Fact(DisplayName = "O início e o final da mesma execução têm chaves distintas e a mesma execução")]
    public void InicioEFinal_MesmaExecucao_ChavesDistintas()
    {
        RegistroDecisaoAcesso permitido = Permitido(Banca);

        RegistroDecisaoAcesso inicio = permitido.ComConsultaDeConta(ConsultaDeContaRegistrada.Inicio());
        RegistroDecisaoAcesso final = permitido.ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.Encontrada));

        inicio.ExecucaoId.Should().Be(Execucao).And.Be(final.ExecucaoId);
        inicio.Chave.Should().NotBe(final.Chave);
        inicio.Chave.Should().NotBe(permitido.Chave);
        final.Chave.Should().NotBe(permitido.Chave);
    }

    [Fact(DisplayName = "Repetir a mesma entrada na mesma execução mantém a chave, qualquer que seja a situação")]
    public void MesmaEntrada_NovaTentativa_MantemAChave()
    {
        RegistroDecisaoAcesso permitido = Permitido(Banca);

        string encontrada = permitido.ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.Encontrada)).Chave;
        string falha = permitido.ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.FalhaNaBusca)).Chave;

        falha.Should().Be(encontrada);
        permitido.ComConsultaDeConta(ConsultaDeContaRegistrada.Inicio()).Chave
            .Should().Be(permitido.ComConsultaDeConta(ConsultaDeContaRegistrada.Inicio()).Chave);
    }

    [Fact(DisplayName = "Outra execução da consulta, pela mesma pessoa e banca, é outro acesso nas duas entradas")]
    public void OutraExecucao_EOutroAcesso()
    {
        ConsultaDeContaRegistrada inicio = ConsultaDeContaRegistrada.Inicio();

        Permitido(Banca, Guid.CreateVersion7()).ComConsultaDeConta(inicio).Chave
            .Should().NotBe(Permitido(Banca, Execucao).ComConsultaDeConta(inicio).Chave);
    }

    [Fact(DisplayName = "O início não leva situação, porque a busca ainda não terminou")]
    public void Inicio_SemSituacao()
    {
        ConsultaDeContaRegistrada inicio = ConsultaDeContaRegistrada.Inicio();

        (inicio.Momento, inicio.Situacao, inicio.BancaSolicitadaId).Should()
            .Be((MomentoDaConsultaDeConta.Inicio, (SituacaoDaBuscaDeConta?)null, (Guid?)null));
    }

    [Theory(DisplayName = "A decisão negada só admite a entrada final com a busca não executada")]
    [InlineData(null)]
    [InlineData(SituacaoDaBuscaDeConta.Encontrada)]
    [InlineData(SituacaoDaBuscaDeConta.SemContaDisponivel)]
    [InlineData(SituacaoDaBuscaDeConta.FalhaNaBusca)]
    public void Negada_ComOutraSituacao_Recusa(SituacaoDaBuscaDeConta? situacao)
    {
        RegistroDecisaoAcesso negada = Negado(ResourceSemBanca());
        ConsultaDeContaRegistrada consulta = situacao is { } valor
            ? ConsultaDeContaRegistrada.Final(valor)
            : ConsultaDeContaRegistrada.Inicio();

        Action acao = () => negada.ComConsultaDeConta(consulta);

        acao.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "A decisão negada registra a busca não executada")]
    public void Negada_BuscaNaoExecutada_Registra()
    {
        RegistroDecisaoAcesso registro = Negado(ResourceSemBanca())
            .ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.BuscaNaoExecutada));

        registro.Permitido.Should().BeFalse();
        registro.ConsultaDeConta!.Situacao.Should().Be(SituacaoDaBuscaDeConta.BuscaNaoExecutada);
    }

    [Fact(DisplayName = "A decisão permitida também registra a busca não executada, como no CPF inválido")]
    public void Permitida_BuscaNaoExecutada_Registra() =>
        Permitido(Banca).ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.BuscaNaoExecutada))
            .ConsultaDeConta!.Situacao.Should().Be(SituacaoDaBuscaDeConta.BuscaNaoExecutada);

    [Fact(DisplayName = "Quando o lugar da banca não se resolve, o recurso fica ausente e a banca solicitada vai à parte")]
    public void SemBancaResolvida_BancaSolicitadaVaiAParte()
    {
        Guid solicitada = Guid.CreateVersion7();

        RegistroDecisaoAcesso registro = Negado(ResourceSemBanca())
            .ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.BuscaNaoExecutada, solicitada));

        registro.ResourceId.Should().BeNull();
        registro.ConsultaDeConta!.BancaSolicitadaId.Should().Be(solicitada);
    }

    [Fact(DisplayName = "A banca solicitada não acompanha o registro que já tem a banca como recurso")]
    public void BancaSolicitada_ComRecursoResolvido_Recusa()
    {
        RegistroDecisaoAcesso permitido = Permitido(Banca);
        ConsultaDeContaRegistrada consulta = ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.BuscaNaoExecutada, Banca);

        Action acao = () => permitido.ComConsultaDeConta(consulta);

        acao.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "O registro com a banca resolvida guarda a banca como recurso e nenhuma banca solicitada")]
    public void BancaResolvida_RecursoEBancaESemSolicitada()
    {
        RegistroDecisaoAcesso registro = Permitido(Banca)
            .ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.SemContaDisponivel));

        registro.ResourceId.Should().Be(Banca);
        registro.ConsultaDeConta!.BancaSolicitadaId.Should().BeNull();
    }

    [Fact(DisplayName = "A situação desconhecida e a banca solicitada vazia são recusadas")]
    public void Final_ComValoresInvalidos_Recusa()
    {
        Action situacao = () => ConsultaDeContaRegistrada.Final((SituacaoDaBuscaDeConta)99);
        Action banca = () => ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.BuscaNaoExecutada, Guid.Empty);

        situacao.Should().Throw<ArgumentOutOfRangeException>();
        banca.Should().Throw<ArgumentException>();
    }

    private static ResourceContext ResourceDaBanca(Guid banca) =>
        ResourceContext.From("banca-da-fase", ClassificacaoDeProtecao.Interno, Guid.CreateVersion7(), Guid.CreateVersion7(), resourceId: banca).Value!;

    private static ResourceContext ResourceSemBanca() =>
        ResourceContext.From("banca-da-fase", ClassificacaoDeProtecao.Interno, processoId: Guid.CreateVersion7()).Value!;

    private static RegistroDecisaoAcesso Permitido(Guid banca, Guid? execucao = null) =>
        RegistroDecisaoAcesso.De(
            Sujeito(concessoes: ConcessaoInstitucional()),
            Requisito(ClassificacaoDeProtecao.Pessoal),
            ResourceDaBanca(banca),
            RequisicaoDaExecucao(execucao ?? Execucao),
            AuthorizationDecision.Permitir(ConcessaoInstitucional()));

    private static RegistroDecisaoAcesso Negado(ResourceContext resource) =>
        RegistroDecisaoAcesso.De(
            Sujeito(),
            Requisito(ClassificacaoDeProtecao.Pessoal),
            resource,
            RequisicaoDaExecucao(Execucao),
            AuthorizationDecision.Negar(MotivoNegativa.ContextoObrigatorioAusente));

    private static AuthorizationRequestContext RequisicaoDaExecucao(Guid execucao) =>
        AuthorizationRequestContext.From("req-consulta", Agora, OrigemRequisicao.Api, execucaoId: execucao).Value!;
}
