using System;
using PlayFab;
using PlayFab.ClientModels;
namespace Mokra {
    public sealed partial class MokraPlayFab {
        public void ChangeMosFriend(string player,bool remove,Action<string> done){
            if(!IsReady||string.IsNullOrEmpty(ticket)){done("Sign in first.");return;}
            string session=ticket;var context=new PlayFabAuthenticationContext{ClientSessionTicket=session,PlayFabId=PlayFabId};
            void Ok(){if(this&&ticket==session)done(null);}
            void Fail(PlayFabError error){if(this&&ticket==session)done("Friend update failed. Check the username and try again.");}
            if(remove)PlayFabClientAPI.RemoveFriend(new RemoveFriendRequest{AuthenticationContext=context,FriendPlayFabId=player},r=>Ok(),Fail);
            else PlayFabClientAPI.AddFriend(new AddFriendRequest{AuthenticationContext=context,FriendTitleDisplayName=player},r=>{if(r.Created)Ok();else done("Already added, or the account could not be added.");},Fail);
        }
    }
}
