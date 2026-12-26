namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtosDaBanca;

using System.Net.Http.Headers;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As consultas da banca que entregam dado do cadastro.</summary>
public enum ConsultaDaBanca
{
    Arquivo,
    Foto,
    Cpf,
    CpfNaBancaQueVota,
}

/// <summary>Uma consulta pronta para ser pedida por quem tem acesso a ela.</summary>
/// <param name="Cenario">O cenário a desfazer ao fim.</param>
/// <param name="Metodo">O método HTTP da consulta.</param>
/// <param name="Rota">O endereço da consulta.</param>
/// <param name="Entregue">O trecho que só a resposta que entrega o dado tem.</param>
/// <param name="DaEntrega">Se o registro é o da entrega do dado.</param>
/// <param name="Reservados">O que nenhum registro nem recusa pode trazer.</param>
/// <param name="Recusadas">As permissões cuja falta a rota registra.</param>
internal sealed record ConsultaDaBancaDeTeste(
    ArquivosDoCadastroDeTeste Cenario,
    HttpMethod Metodo,
    string Rota,
    string Entregue,
    Func<RegistroDecisaoAcesso, bool> DaEntrega,
    string[] Reservados,
    string[] Recusadas) : IAsyncDisposable
{
    internal LeituraPelaRotaDeTeste Quem => Cenario.Leitura;

    public ValueTask DisposeAsync() => Cenario.DisposeAsync();

    internal static Task<ConsultaDaBancaDeTeste> PrepararAsync(CascadingFixture fixture, ConsultaDaBanca consulta) => consulta switch
    {
        ConsultaDaBanca.Arquivo => ArquivoAsync(ArquivosDoCadastroDeTeste.CriarAsync(fixture)),
        ConsultaDaBanca.Foto => ArquivoAsync(ArquivosDoCadastroDeTeste.CriarComFotoAsync(fixture)),
        ConsultaDaBanca.Cpf => CpfAsync(
            ArquivosDoCadastroDeTeste.CriarComPreAnaliseAsync(fixture, TipoDeBanca.Heteroidentificacao),
            [PermissaoSelecao.AvaliacoesAvaliar.Codigo]),
        ConsultaDaBanca.CpfNaBancaQueVota => CpfAsync(ArquivosDoCadastroDeTeste.CriarComVotacaoAsync(fixture),
            [PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConduzir.Codigo]),
        _ => throw new ArgumentOutOfRangeException(nameof(consulta), consulta, null),
    };

    internal async Task<HttpResponseMessage> PedirAsync(HttpClient cliente)
    {
        using HttpRequestMessage pedido = new(Metodo, new Uri(Rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Quem.Pessoa.Conta);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<ConsultaDaBancaDeTeste> ArquivoAsync(Task<ArquivosDoCadastroDeTeste> criar)
    {
        ArquivosDoCadastroDeTeste cenario = await criar;
        CadastroComArquivos cadastro = await NovoAsync(cenario);
        ArquivoDaApresentacao arquivo = cadastro.Arquivos.Single();
        return new(cenario, HttpMethod.Get, cenario.Leitura.Rota(ArquivosDoCadastroDeTeste.Caminho(cadastro.CadastroId, arquivo.Id)),
            "\"url\"", registro => registro.ResourceId == arquivo.Id, [.. DaPessoa(), arquivo.HashSha256!],
            [PermissaoSelecao.AvaliacoesAvaliar.Codigo]);
    }

    private static async Task<ConsultaDaBancaDeTeste> CpfAsync(Task<ArquivosDoCadastroDeTeste> criar, string[] recusadas)
    {
        ArquivosDoCadastroDeTeste cenario = await criar;
        CadastroComArquivos cadastro = await NovoAsync(cenario);
        return new(cenario, HttpMethod.Post,
            cenario.Leitura.Rota($"{LeituraPelaRotaDeTeste.Cadastro(cadastro.CadastroId)}/cpf/revelacao"), "\"valor\"",
            static registro => registro.Permissao == PermissaoSelecao.DadosIdentificadoresRevelar.Codigo, DaPessoa(), recusadas);
    }

    private static async Task<CadastroComArquivos> NovoAsync(ArquivosDoCadastroDeTeste cenario)
    {
        await cenario.Leitura.Pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConduzir.Codigo,
            PermissaoSelecao.AvaliacoesConsultar.Codigo, PermissaoSelecao.DadosIdentificadoresRevelar.Codigo);
        CadastroComArquivos cadastro = await cenario.NovoAsync(
            await cenario.Leitura.Pessoa.DesignarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        await cenario.IdentificarAsync(cadastro);
        return cadastro;
    }

    private static string[] DaPessoa() =>
    [
        PersonasDeTeste.FernandaDrumond.Valor, PersonasDeTeste.FernandaDrumond.Formatado,
        PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond,
    ];
}
