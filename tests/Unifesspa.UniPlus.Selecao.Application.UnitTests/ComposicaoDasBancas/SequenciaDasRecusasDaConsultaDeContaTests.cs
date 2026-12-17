namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Cada recusa da consulta de conta, na ordem do desenho: leitura da versão publicada, permissão, leitura do corpo e CPF, limite,
/// registro de início, busca e registro final. Para cada caso a sequência completa de chamadas às portas e o desfecho são
/// comparados por inteiro, o que prova também o que não foi chamado antes da hora.
/// </summary>
public sealed class SequenciaDasRecusasDaConsultaDeContaTests
{
    private const string Versao = "versao.ler";
    private const string Permissao = "permissao.avaliar";
    private const string Corpo = "corpo.ler";
    private const string Limite = "limite.reservar";
    private const string Inicio = "registro.inicio";
    private const string Busca = "keycloak.obter";
    private const string FinalNaoExecutada = "registro.final:BuscaNaoExecutada";
    private const string CorpoComCpf = "{\"cpf\":\"529.982.247-25\"}";

    private static readonly Dictionary<string, CasoDaSequencia> Casos = new(StringComparer.Ordinal)
    {
        ["sem sujeito"] = new(SemSujeitoNaRequisicao, CorpoComCpf, [Versao, Permissao], $"recusa:{ProcessoSeletivoErrorCodes.IdentidadeIncompleta}"),
        ["banca fora do lugar"] = new(null, CorpoComCpf, [Versao, Permissao, FinalNaoExecutada], NaoEncontrada, FaseDeOutroLugar: true),
        ["permissão em outra unidade"] = new(OutraUnidade, CorpoComCpf, [Versao, Permissao, FinalNaoExecutada], NaoEncontrada),
        ["corpo ausente"] = new(null, "", [Versao, Permissao, Corpo, FinalNaoExecutada], $"recusa:{InvalidRequestErrorCodes.MissingBody}"),
        ["corpo ilegível"] = new(null, "{", [Versao, Permissao, Corpo, FinalNaoExecutada], $"recusa:{InvalidRequestErrorCodes.Malformed}"),
        ["CPF vazio"] = new(null, "{}", [Versao, Permissao, Corpo, FinalNaoExecutada], "recusa:Cpf.Vazio"),
        ["CPF inválido"] = new(null, "{\"cpf\":\"529.982.247-24\"}", [Versao, Permissao, Corpo, FinalNaoExecutada], "recusa:Cpf.Invalido"),
        ["leitura do corpo falhando"] = new(LeituraDoCorpoFalhando, CorpoComCpf, [Versao, Permissao, Corpo, FinalNaoExecutada], "excecao:IOException"),
        ["limite excedido"] = new(LimiteExcedido, CorpoComCpf, [Versao, Permissao, Corpo, Limite, FinalNaoExecutada], "excecao:LimiteDeConsultasExcedidoException:90"),
        ["reserva não confirmada"] = new(ReservaNaoConfirmada, CorpoComCpf, [Versao, Permissao, Corpo, Limite, FinalNaoExecutada], "excecao:ContasIndisponiveisException"),
        ["registro de início falhando"] = new(RegistroDeInicioFalhando, CorpoComCpf, [Versao, Permissao, Corpo, Limite, Inicio], "excecao:RegistroDeAcessoNaoGravadoException"),
        ["conta ausente"] = new(ContaAusente, CorpoComCpf, [Versao, Permissao, Corpo, Limite, Inicio, Busca, "registro.final:SemContaDisponivel"], $"recusa:{ConsultaDeContaErrorCodes.ContaNaoEncontrada}"),
        ["Keycloak indisponível"] = new(KeycloakIndisponivel, CorpoComCpf, [Versao, Permissao, Corpo, Limite, Inicio, Busca, "registro.final:FalhaNaBusca"], "excecao:ContasIndisponiveisException"),
        ["registro final falhando"] = new(RegistroFinalFalhando, CorpoComCpf, [Versao, Permissao, Corpo, Limite, Inicio, Busca, "registro.final:Encontrada"], "excecao:RegistroDeAcessoNaoGravadoException"),
        ["conta encontrada"] = new(null, CorpoComCpf, [Versao, Permissao, Corpo, Limite, Inicio, Busca, "registro.final:Encontrada"], "sucesso"),
    };

    public static TheoryData<string> NomesDosCasos => [.. Casos.Keys];

    [Theory]
    [MemberData(nameof(NomesDosCasos))]
    public async Task Consultar_CadaRecusa_ChamaSoAsPortasDeAteOndeChegouNaOrdemDoDesenho(string nome)
    {
        CasoDaSequencia caso = Casos[nome];
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.AnotarAsChamadas();
        caso.Preparar?.Invoke(c);
        c.Chamadas.Clear();

        string desfecho = await DesfechoAsync(c, caso);

        c.Chamadas.Should().Equal(caso.Chamadas);
        desfecho.Should().Be(caso.Desfecho);
    }

    private static string NaoEncontrada => $"recusa:{ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada}";

    private static async Task<string> DesfechoAsync(CenarioDaConsultaDeConta c, CasoDaSequencia caso)
    {
        try
        {
            Result<ContaParaDesignacaoDto> resultado = await c.Consultar(ConsultaDoCaso(c, caso));

            return resultado.IsSuccess ? "sucesso" : $"recusa:{resultado.Error!.Code}";
        }
        catch (LimiteDeConsultasExcedidoException excedido)
        {
            return $"excecao:{nameof(LimiteDeConsultasExcedidoException)}:{excedido.TempoRestante.TotalSeconds}";
        }
        catch (Exception falha) when (falha is ContasIndisponiveisException or RegistroDeAcessoNaoGravadoException or IOException)
        {
            return $"excecao:{falha.GetType().Name}";
        }
    }

    private static ConsultarContaParaDesignacaoQuery ConsultaDoCaso(CenarioDaConsultaDeConta c, CasoDaSequencia caso) =>
        c.ConsultaComCorpo(Encoding.UTF8.GetBytes(caso.Corpo), caso.FaseDeOutroLugar ? (Guid.NewGuid(), c.Primeira.Banca) : c.Primeira);

    private static void SemSujeitoNaRequisicao(CenarioDaConsultaDeConta c) => c.DecisaoForcada = SemSujeito.Instancia;

    private static void OutraUnidade(CenarioDaConsultaDeConta c) => c.UnidadeConcedida = Guid.NewGuid();

    private static void LeituraDoCorpoFalhando(CenarioDaConsultaDeConta c) => c.FalhaDaLeituraDoCorpo = new IOException("A leitura do corpo falhou.");

    private static void LimiteExcedido(CenarioDaConsultaDeConta c) =>
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90)));

    private static void ReservaNaoConfirmada(CenarioDaConsultaDeConta c) =>
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new ReservaNaoConfirmada());

    private static void RegistroDeInicioFalhando(CenarioDaConsultaDeConta c) =>
        c.Registro.RegistrarInicioAsync(default!, default).ReturnsForAnyArgs(Task.FromException(NaoGravado()));

    private static void ContaAusente(CenarioDaConsultaDeConta c) =>
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs((ContaEncontrada?)null);

    private static void KeycloakIndisponivel(CenarioDaConsultaDeConta c) =>
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs<Task<ContaEncontrada?>>(_ => throw new ContasIndisponiveisException());

    private static void RegistroFinalFalhando(CenarioDaConsultaDeConta c) =>
        c.Registro.RegistrarFinalAsync(default!, default, default, default).ReturnsForAnyArgs(Task.FromException(NaoGravado()));

    private static RegistroDeAcessoNaoGravadoException NaoGravado() => new(new InvalidOperationException());

    private sealed record CasoDaSequencia(
        Action<CenarioDaConsultaDeConta>? Preparar,
        string Corpo,
        string[] Chamadas,
        string Desfecho,
        bool FaseDeOutroLugar = false);
}
