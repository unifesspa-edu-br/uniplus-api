namespace Unifesspa.UniPlus.ArchTests.Fixtures;

using Unifesspa.UniPlus.Authorization.Abstractions;

/// <summary>
/// Controllers mínimos que servem de contraprova às regras de autorização: cada regra tem de
/// rejeitar o que está marcado como violação e aceitar o que está marcado como válido.
/// </summary>
internal static class FixturesDeAutorizacao
{
    /// <summary>Serviço de aplicação que decide pelo ponto único: recebe o verificador no construtor.</summary>
    internal sealed class ServicoQueRecebeOVerificador
    {
        public ServicoQueRecebeOVerificador(IVerificadorDeAcesso verificador) => Verificador = verificador;

        public IVerificadorDeAcesso Verificador { get; }
    }

    /// <summary>Serviço de aplicação que não passa pelo ponto único: nada nele chega ao verificador.</summary>
    internal sealed class ServicoQueNaoRecebeOVerificador
    {
        public ServicoQueNaoRecebeOVerificador(TimeProvider relogio) => Relogio = relogio;

        public TimeProvider Relogio { get; }
    }

    /// <summary>Porta de acesso na fase que responde sem consultar o ponto único.</summary>
    internal sealed class PortaDeAcessoSemVerificador : Unifesspa.UniPlus.Selecao.Contracts.IAcessoNaFaseDoProcesso
    {
        public Task<Unifesspa.UniPlus.Selecao.Contracts.AcessoNaFase> ExigirAsync(
            Unifesspa.UniPlus.Authorization.Contracts.PermissionRequirement permissao,
            Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Unifesspa.UniPlus.Selecao.Contracts.AcessoNaFase> ExigirSemEntregarDadoAsync(
            Unifesspa.UniPlus.Authorization.Contracts.PermissionRequirement permissao,
            Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Unifesspa.UniPlus.Authorization.Projecao.DecisoesDaProjecao> DecidirClassesAsync(
            Unifesspa.UniPlus.Authorization.Projecao.IPortaDePermissaoPorPar porta,
            IEnumerable<(Unifesspa.UniPlus.Authorization.Projecao.NaturezaDoItem Natureza,
                Unifesspa.UniPlus.Kernel.Domain.Enums.ClassificacaoDeProtecao Classificacao)> pares,
            Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Unifesspa.UniPlus.Selecao.Contracts.AcessoNaFase> RegistrarInscricoesExibidasAsync(
            Unifesspa.UniPlus.Authorization.Contracts.PermissionRequirement permissao,
            Guid processoSeletivoId, Guid faseId, IReadOnlyCollection<Guid> inscricaoIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    internal sealed class MensagemDireta;
    internal sealed class MensagemPorServico;
    internal sealed class MensagemSemVerificador;

    internal static class HandlerDireto
    {
        public static void Handle(MensagemDireta mensagem, IVerificadorDeAcesso verificador) { }
    }

    internal static class HandlerPorServico
    {
        public static void Handle(MensagemPorServico mensagem, ServicoQueRecebeOVerificador servico) { }
    }

    internal static class HandlerSemVerificador
    {
        public static void Handle(MensagemSemVerificador mensagem, ServicoQueNaoRecebeOVerificador servico) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class FiltroSemMarca : Attribute, Microsoft.AspNetCore.Mvc.Filters.IAuthorizationFilter
    {
        public void OnAuthorization(Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext context) { }
    }
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class ExigenciaSemVerificador : Attribute, Unifesspa.UniPlus.Infrastructure.Core.Authorization.IExigeAutorizacaoAlemDoLogin;
}
